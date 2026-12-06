using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LeadDesk.Simulator.Tests;

public sealed class LeadDeliveryTests
{
    private const string Authority = "http://idp.test/realms/leaddesk";
    private const string TokenEndpoint = "http://idp.test/realms/leaddesk/token";

    private readonly StubHandler _handler = new();
    private readonly LeadDelivery _delivery;

    public LeadDeliveryTests()
    {
        var options = Options.Create(new SimulatorOptions
        {
            ApiBaseUrl = new Uri("http://api.test"),
            Authority = new Uri(Authority),
            ClientId = "leaddesk-booking-platform",
            ClientSecret = "secret",
        });
        var http = new HttpClient(_handler);
        _delivery = new LeadDelivery(
            http, new TokenClient(http, options, TimeProvider.System), new SampleLeads(new Random(7)), options,
            NullLogger<LeadDelivery>.Instance);
    }

    [Fact]
    public async Task A_5xx_keeps_the_lead_and_the_next_send_repeats_its_external_ref()
    {
        _handler.ApiResponses.Enqueue(HttpStatusCode.ServiceUnavailable);
        _handler.ApiResponses.Enqueue(HttpStatusCode.Created);

        Assert.Equal(DeliveryOutcome.WillRetry, await _delivery.SendNextAsync(CancellationToken.None));
        Assert.Equal(DeliveryOutcome.Created, await _delivery.SendNextAsync(CancellationToken.None));

        Assert.Equal(2, _handler.SentRefs.Count);
        Assert.Equal(_handler.SentRefs[0], _handler.SentRefs[1]);
    }

    [Fact]
    public async Task A_network_error_keeps_the_lead()
    {
        _handler.ApiResponses.Enqueue(null);
        _handler.ApiResponses.Enqueue(HttpStatusCode.OK);

        Assert.Equal(DeliveryOutcome.WillRetry, await _delivery.SendNextAsync(CancellationToken.None));
        Assert.Equal(DeliveryOutcome.AlreadyReceived, await _delivery.SendNextAsync(CancellationToken.None));

        Assert.Equal(2, _handler.SentRefs.Count);
        Assert.Equal(_handler.SentRefs[0], _handler.SentRefs[1]);
    }

    [Theory]
    [InlineData(HttpStatusCode.Created, DeliveryOutcome.Created)]
    [InlineData(HttpStatusCode.OK, DeliveryOutcome.AlreadyReceived)]
    public async Task An_acknowledged_lead_is_followed_by_a_new_one(HttpStatusCode status, DeliveryOutcome outcome)
    {
        _handler.ApiResponses.Enqueue(status);
        _handler.ApiResponses.Enqueue(HttpStatusCode.Created);

        Assert.Equal(outcome, await _delivery.SendNextAsync(CancellationToken.None));
        await _delivery.SendNextAsync(CancellationToken.None);

        Assert.NotEqual(_handler.SentRefs[0], _handler.SentRefs[1]);
    }

    [Fact]
    public async Task A_401_gets_a_fresh_token_once_and_resends_the_same_lead()
    {
        _handler.ApiResponses.Enqueue(HttpStatusCode.Unauthorized);
        _handler.ApiResponses.Enqueue(HttpStatusCode.Created);

        Assert.Equal(DeliveryOutcome.WillRetry, await _delivery.SendNextAsync(CancellationToken.None));
        Assert.Equal(DeliveryOutcome.Created, await _delivery.SendNextAsync(CancellationToken.None));

        Assert.Equal(2, _handler.TokenRequests);
        Assert.Equal(["token-1", "token-2"], _handler.SentTokens);
        Assert.Equal(_handler.SentRefs[0], _handler.SentRefs[1]);
    }

    [Fact]
    public async Task A_400_drops_the_lead()
    {
        _handler.ApiResponses.Enqueue(HttpStatusCode.BadRequest);
        _handler.ApiResponses.Enqueue(HttpStatusCode.Created);

        Assert.Equal(DeliveryOutcome.Dropped, await _delivery.SendNextAsync(CancellationToken.None));
        await _delivery.SendNextAsync(CancellationToken.None);

        Assert.NotEqual(_handler.SentRefs[0], _handler.SentRefs[1]);
    }

    [Fact]
    public async Task Discovers_the_token_endpoint_and_reuses_the_token_within_its_lifetime()
    {
        _handler.ApiResponses.Enqueue(HttpStatusCode.Created);
        _handler.ApiResponses.Enqueue(HttpStatusCode.Created);

        await _delivery.SendNextAsync(CancellationToken.None);
        await _delivery.SendNextAsync(CancellationToken.None);

        Assert.Equal(1, _handler.DiscoveryRequests);
        Assert.Equal(1, _handler.TokenRequests);
        Assert.Equal(["token-1", "token-1"], _handler.SentTokens);
        Assert.Contains("grant_type=client_credentials", _handler.TokenBodies[0], StringComparison.Ordinal);
        Assert.Contains("scope=leads%3Aingest", _handler.TokenBodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sends_the_lead_as_camel_case_json_to_the_intake_route()
    {
        _handler.ApiResponses.Enqueue(HttpStatusCode.Created);

        await _delivery.SendNextAsync(CancellationToken.None);

        var body = JsonDocument.Parse(Assert.Single(_handler.ApiBodies)).RootElement;
        Assert.Equal(
            ["email", "externalRef", "fullName", "message", "phone", "serviceInterest", "source"],
            body.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
    }

    /// <summary>Plays the identity provider and the LeadDesk API. A null API response is a network error.</summary>
    private sealed class StubHandler : HttpMessageHandler
    {
        public Queue<HttpStatusCode?> ApiResponses { get; } = new();
        public List<string> SentRefs { get; } = [];
        public List<string> SentTokens { get; } = [];
        public List<string> ApiBodies { get; } = [];
        public List<string> TokenBodies { get; } = [];
        public int DiscoveryRequests { get; private set; }
        public int TokenRequests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            if (url == $"{Authority}/.well-known/openid-configuration")
            {
                DiscoveryRequests++;
                return Json($$"""{ "issuer": "{{Authority}}", "token_endpoint": "{{TokenEndpoint}}" }""");
            }

            if (url == TokenEndpoint)
            {
                TokenRequests++;
                TokenBodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
                return Json($$"""{ "access_token": "token-{{TokenRequests}}", "expires_in": 300, "token_type": "Bearer" }""");
            }

            Assert.Equal("http://api.test/api/leads", url);
            Assert.Equal(HttpMethod.Post, request.Method);
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            ApiBodies.Add(body);
            SentRefs.Add(JsonDocument.Parse(body).RootElement.GetProperty("externalRef").GetString()!);
            SentTokens.Add(request.Headers.Authorization!.Parameter!);
            return ApiResponses.Dequeue() is { } status
                ? new HttpResponseMessage(status)
                : throw new HttpRequestException("Connection refused");
        }

        private static HttpResponseMessage Json(string json) =>
            new(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
    }
}
