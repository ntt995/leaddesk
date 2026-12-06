using System.Net;
using System.Text.Json;
using LeadDesk.Domain.Users;
using LeadDesk.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDesk.Api.Tests.Users;

[Collection(ApiCollection.Name)]
public sealed class MeTests(LeadDeskApiFactory factory)
{
    private async Task<JsonElement> GetMeAsync(TestUser user)
    {
        using var client = factory.CreateClientAs(user);
        var response = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private async Task<List<User>> UsersAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LeadDeskDbContext>();
        return await db.Users.AsNoTracking().ToListAsync();
    }

    [Fact]
    public async Task Creates_the_user_on_the_first_call_from_the_token()
    {
        await factory.ResetAsync();

        var me = await GetMeAsync(TestUser.Maya);

        Assert.Equal(
            ["displayName", "email", "id", "permissions"],
            me.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal("Maya Chen", me.GetProperty("displayName").GetString());
        Assert.Equal("maya.chen@example.com", me.GetProperty("email").GetString());
        var stored = Assert.Single(await UsersAsync());
        Assert.Equal(me.GetProperty("id").GetGuid(), stored.Id);
        Assert.Equal("kc-maya", stored.Subject);
        Assert.Equal("Maya Chen", stored.DisplayName);
    }

    [Fact]
    public async Task Keeps_the_id_and_refreshes_name_and_email_on_later_calls()
    {
        await factory.ResetAsync();
        var first = await GetMeAsync(TestUser.Maya);

        var second = await GetMeAsync(TestUser.Maya with { Name = "Maya Chen-Ortiz", Email = null });

        Assert.Equal(first.GetProperty("id").GetGuid(), second.GetProperty("id").GetGuid());
        Assert.Equal("Maya Chen-Ortiz", second.GetProperty("displayName").GetString());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("email").ValueKind);
        var stored = Assert.Single(await UsersAsync());
        Assert.Equal("Maya Chen-Ortiz", stored.DisplayName);
        Assert.Null(stored.Email);
    }

    [Fact]
    public async Task Falls_back_to_preferred_username_then_subject_for_the_display_name()
    {
        await factory.ResetAsync();

        var byUsername = await GetMeAsync(new TestUser("kc-1", Name: null, Email: null, PreferredUsername: "leo.martins"));
        var bySubject = await GetMeAsync(new TestUser("kc-2", Name: " ", Email: null));

        Assert.Equal("leo.martins", byUsername.GetProperty("displayName").GetString());
        Assert.Equal("kc-2", bySubject.GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task Parallel_first_calls_for_one_subject_leave_one_user()
    {
        await factory.ResetAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => GetMeAsync(TestUser.Leo)));

        Assert.Single(results.Select(me => me.GetProperty("id").GetGuid()).Distinct());
        Assert.Single(await UsersAsync());
    }

    public static TheoryData<string, string[]> PermissionsByUser => new()
    {
        { "maya", ["activities:log", "leads:change-status", "leads:read"] },
        { "leo", ["activities:log", "leads:change-status", "leads:read"] },
        { "olivia", ["leads:read"] },
        { "none", [] },
    };

    [Theory]
    [MemberData(nameof(PermissionsByUser))]
    public async Task Returns_the_permissions_the_users_roles_grant(string who, string[] expected)
    {
        await factory.ResetAsync();
        var user = who switch
        {
            "maya" => TestUser.Maya,
            "leo" => TestUser.Leo,
            "olivia" => TestUser.Olivia,
            _ => TestUser.NoRole,
        };

        var me = await GetMeAsync(user);

        Assert.Equal(expected, me.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()));
    }
}
