using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LeadDesk.Domain.Leads;
using Microsoft.IdentityModel.Tokens;

namespace LeadDesk.Api.Tests.Auth;

[Collection(ApiCollection.Name)]
public sealed class AuthenticationTests(LeadDeskApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static readonly SymmetricSecurityKey OtherKey =
        new(Encoding.UTF8.GetBytes("some-other-signing-key-0123456789-abcdefgh"));

    private static readonly string[] Rejections = ["none", "other-key", "wrong-audience", "expired", "no-sub"];

    private static readonly (string Method, string Route)[] ProtectedRoutes =
    [
        ("GET", "/api/leads"),
        ("GET", "/api/leads/{id}"),
        ("GET", "/api/leads/{id}/activities"),
        ("POST", "/api/leads/{id}/activities"),
        ("PATCH", "/api/leads/{id}/status"),
        ("POST", "/api/leads"),
        ("GET", "/api/me"),
    ];

    public static TheoryData<string, string> Routes
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var (method, route) in ProtectedRoutes) data.Add(method, route);
            return data;
        }
    }

    /// <summary>Every protected route with every kind of token that must not get in.</summary>
    public static TheoryData<string, string, string> RejectedRequests
    {
        get
        {
            var data = new TheoryData<string, string, string>();
            foreach (var (method, route) in ProtectedRoutes)
            {
                foreach (var rejection in Rejections) data.Add(method, route, rejection);
            }

            return data;
        }
    }

    private static string? TokenFor(string rejection) => rejection switch
    {
        "none" => null,
        "other-key" => LeadDeskApiFactory.CreateToken(TestUser.Maya, d =>
            d.SigningCredentials = new SigningCredentials(OtherKey, SecurityAlgorithms.HmacSha256)),
        "wrong-audience" => LeadDeskApiFactory.CreateToken(TestUser.Maya, d => d.Audience = "account"),
        "expired" => LeadDeskApiFactory.CreateToken(TestUser.Maya, d =>
        {
            d.IssuedAt = DateTime.UtcNow.AddHours(-1);
            d.NotBefore = DateTime.UtcNow.AddHours(-1);
            d.Expires = DateTime.UtcNow.AddMinutes(-30);
        }),
        "no-sub" => LeadDeskApiFactory.CreateToken(TestUser.Maya with { Subject = null }),
        _ => throw new ArgumentOutOfRangeException(nameof(rejection)),
    };

    private static bool IsIntake(string method, string route) => method == "POST" && route == "/api/leads";

    private async Task<HttpResponseMessage> SendAsync(string method, string route, string? token)
    {
        var lead = Lead.Receive("auth-1", "test", "Lead auth", "+1 555 0100", "auth@example.com",
            "Teeth whitening", null, Now.AddDays(-1), Now);
        await factory.ResetAsync(lead);

        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), route.Replace("{id}", lead.Id.ToString()));
        if (token is not null) request.Headers.Authorization = LeadDeskApiFactory.Bearer(token);
        if (IsIntake(method, route))
        {
            request.Content = JsonContent.Create(new
            {
                externalRef = "auth-intake", source = "booking-platform", fullName = "Intake Lead",
                phone = "+1 555 0101", email = "intake@example.com", serviceInterest = "Teeth whitening",
            });
        }
        else if (method == "POST")
        {
            request.Content = JsonContent.Create(new { type = "Call", note = "Called.", occurredAt = Now });
        }

        if (method == "PATCH") request.Content = JsonContent.Create(new { status = "Qualified", version = lead.Version });
        return await client.SendAsync(request);
    }

    [Theory]
    [MemberData(nameof(RejectedRequests))]
    public async Task Rejects_a_request_without_a_valid_token_with_401_problem_details(
        string method, string route, string rejection)
    {
        var response = await SendAsync(method, route, TokenFor(rejection));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(401, body.GetProperty("status").GetInt32());
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Lets_a_valid_token_in(string method, string route)
    {
        // Intake is the booking platform's route; every other route is a user's.
        var caller = IsIntake(method, route) ? TestUser.BookingPlatform : TestUser.Maya;
        var response = await SendAsync(method, route, LeadDeskApiFactory.CreateToken(caller));

        Assert.Equal(method == "POST" ? HttpStatusCode.Created : HttpStatusCode.OK, response.StatusCode);
    }
}
