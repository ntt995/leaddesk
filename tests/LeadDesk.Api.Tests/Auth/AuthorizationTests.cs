using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LeadDesk.Domain.Leads;
using LeadDesk.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDesk.Api.Tests.Auth;

/// <summary>401 without a token is covered by AuthenticationTests; this is the 403/200 matrix by role and scope.</summary>
[Collection(ApiCollection.Name)]
public sealed class AuthorizationTests(LeadDeskApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static readonly TestUser UnknownRole =
        new("kc-unknown", "Uma Known", "uma@example.com", RoleList: ["unknown-role"]);

    /// <summary>A token with a subject but no LeadDesk role and no ingest scope, like another client's service account.</summary>
    private static readonly TestUser NoScope =
        new("kc-other-client", null, null, "service-account-other-client", Scope: "profile email");

    private static readonly (string Method, string Route)[] LeadRoutes =
    [
        ("GET", "/api/leads"),
        ("GET", "/api/leads/{id}"),
        ("GET", "/api/leads/{id}/activities"),
        ("POST", "/api/leads/{id}/activities"),
        ("PATCH", "/api/leads/{id}/status"),
        ("POST", "/api/leads"),
    ];

    private static readonly string[] Callers = ["maya", "leo", "olivia", "none", "unknown", "booking", "no-scope"];

    private static TestUser UserNamed(string who) => who switch
    {
        "maya" => TestUser.Maya,
        "leo" => TestUser.Leo,
        "olivia" => TestUser.Olivia,
        "none" => TestUser.NoRole,
        "unknown" => UnknownRole,
        "booking" => TestUser.BookingPlatform,
        "no-scope" => NoScope,
        _ => throw new ArgumentOutOfRangeException(nameof(who)),
    };

    private static int Expected(string who, string method, string route)
    {
        if (route == "/api/leads" && method == "POST")
        {
            return who == "booking" ? 201 : 403;
        }

        return who switch
        {
            "maya" or "leo" => method == "POST" ? 201 : 200,
            "olivia" => method == "GET" ? 200 : 403,
            _ => 403,
        };
    }

    /// <summary>Every lead route for every caller, with the expected status.</summary>
    public static TheoryData<string, string, string, int> Matrix
    {
        get
        {
            var data = new TheoryData<string, string, string, int>();
            foreach (var (method, route) in LeadRoutes)
            {
                foreach (var who in Callers) data.Add(who, method, route, Expected(who, method, route));
            }

            return data;
        }
    }

    private async Task<T> QueryAsync<T>(Func<LeadDeskDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<LeadDeskDbContext>());
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Each_route_requires_its_permission(string who, string method, string route, int expected)
    {
        var lead = Lead.Receive("authz-1", "test", "Lead authz", "+1 555 0100", "authz@example.com",
            "Teeth whitening", null, Now.AddDays(-1), Now);
        await factory.ResetAsync(lead);

        using var client = factory.CreateClientAs(UserNamed(who));
        using var request = new HttpRequestMessage(new HttpMethod(method), route.Replace("{id}", lead.Id.ToString()));
        if (method == "POST") request.Content = route == "/api/leads" ? IntakeBody() : ActivityBody();
        if (method == "PATCH") request.Content = JsonContent.Create(new { status = "Qualified", version = lead.Version });
        var response = await client.SendAsync(request);

        Assert.Equal((HttpStatusCode)expected, response.StatusCode);
        if (expected == 403)
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal(403, body.GetProperty("status").GetInt32());
            // Refused before the endpoint runs: nothing is written.
            Assert.Equal(0, await QueryAsync(db => db.Activities.CountAsync()));
            Assert.Equal(0, await QueryAsync(db => db.Users.CountAsync()));
            // Single: an intake refused here added no lead.
            Assert.Equal(LeadStatus.New, await QueryAsync(db => db.Leads.Select(stored => stored.Status).SingleAsync()));
        }
    }

    private static JsonContent ActivityBody() => JsonContent.Create(new { type = "Call", note = "Called.", occurredAt = Now });

    private static JsonContent IntakeBody() => JsonContent.Create(new
    {
        externalRef = "authz-intake",
        source = "booking-platform",
        fullName = "Intake Lead",
        phone = "+1 555 0101",
        email = "intake@example.com",
        serviceInterest = "Teeth whitening",
    });

    [Theory]
    [InlineData("none")]
    [InlineData("unknown")]
    public async Task A_signed_in_user_without_a_LeadDesk_role_still_gets_me(string who)
    {
        await factory.ResetAsync();
        using var client = factory.CreateClientAs(UserNamed(who));

        var response = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Empty(me.GetProperty("permissions").EnumerateArray());
    }

    [Fact]
    public async Task A_reader_still_gets_404_for_an_unknown_lead()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClientAs(TestUser.Olivia);

        var response = await client.GetAsync($"/api/leads/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
