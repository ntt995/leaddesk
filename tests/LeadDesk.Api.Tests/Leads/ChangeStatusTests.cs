using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;
using LeadDesk.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDesk.Api.Tests.Leads;

[Collection(ApiCollection.Name)]
public sealed class ChangeStatusTests(LeadDeskApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    /// <summary>A lead at <paramref name="status"/>, saved so its <c>Version</c> holds the stored xmin.</summary>
    private async Task<Lead> SeedAsync(string externalRef, LeadStatus status = LeadStatus.Contacted)
    {
        var lead = Lead.Receive(externalRef, "test", $"Lead {externalRef}", "+1 555 0100", $"{externalRef}@example.com",
            "Teeth whitening", null, Now.AddDays(-1), Now);
        if (status != LeadStatus.New) lead.ChangeStatus(status, Now);
        await factory.ResetAsync(lead);
        return lead;
    }

    private async Task<HttpResponseMessage> PatchAsync(Guid leadId, object body, TestUser? user = null)
    {
        using var client = factory.CreateClientAs(user);
        return await client.PatchAsJsonAsync($"/api/leads/{leadId}/status", body);
    }

    private async Task<HttpResponseMessage> PatchRawAsync(Guid leadId, string json)
    {
        using var client = factory.CreateClientAs();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PatchAsync($"/api/leads/{leadId}/status", content);
    }

    private async Task<T> QueryAsync<T>(Func<LeadDeskDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<LeadDeskDbContext>());
    }

    private Task<Lead> LoadLeadAsync(Guid id) =>
        QueryAsync(db => db.Leads.AsNoTracking().SingleAsync(lead => lead.Id == id));

    private Task<List<Activity>> EntriesAsync() => QueryAsync(db => db.Activities.AsNoTracking().ToListAsync());

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<JsonElement> AssertBadRequestAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await BodyAsync(response);
        Assert.Equal(400, body.GetProperty("status").GetInt32());
        return body;
    }

    private static void AssertFieldError(JsonElement problem, string field) =>
        Assert.Contains(
            problem.GetProperty("errors").EnumerateObject(),
            error => string.Equals(error.Name, field, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public async Task Changes_the_status_returns_the_fresh_details_and_logs_one_entry()
    {
        var lead = await SeedAsync("qualify");

        var response = await PatchAsync(lead.Id, new { status = "Qualified", version = lead.Version }, TestUser.Leo);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await BodyAsync(response);
        Assert.Equal(lead.Id.ToString(), body.GetProperty("id").GetString());
        Assert.Equal("Qualified", body.GetProperty("status").GetString());
        var stored = await LoadLeadAsync(lead.Id);
        Assert.Equal(stored.Version, body.GetProperty("version").GetUInt32());
        Assert.NotEqual(lead.Version, stored.Version);
        Assert.Equal(LeadStatus.Qualified, stored.Status);
        Assert.Null(stored.LastActivityAt);

        var entry = Assert.Single(await EntriesAsync());
        var leo = await QueryAsync(db => db.Users.AsNoTracking().SingleAsync(user => user.Subject == "kc-leo"));
        Assert.Equal(ActivityType.StatusChange, entry.Type);
        Assert.Equal(LeadStatus.Contacted, entry.FromStatus);
        Assert.Equal(LeadStatus.Qualified, entry.ToStatus);
        Assert.Equal("", entry.Note);
        Assert.Equal(leo.Id, entry.CreatedByUserId);
    }

    [Fact]
    public async Task Setting_the_current_status_again_is_a_no_op()
    {
        var lead = await SeedAsync("same", LeadStatus.Booked);

        var response = await PatchAsync(lead.Id, new { status = "Booked", version = lead.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await BodyAsync(response);
        Assert.Equal("Booked", body.GetProperty("status").GetString());
        Assert.Equal(lead.Version, body.GetProperty("version").GetUInt32());
        Assert.Empty(await EntriesAsync());
    }

    [Fact]
    public async Task Rejects_going_back_to_new_and_writes_nothing()
    {
        var lead = await SeedAsync("back-to-new");

        var problem = await AssertBadRequestAsync(await PatchAsync(lead.Id, new { status = "New", version = lead.Version }));

        AssertFieldError(problem, "status");
        Assert.Equal(LeadStatus.Contacted, (await LoadLeadAsync(lead.Id)).Status);
        Assert.Empty(await EntriesAsync());
    }

    [Theory]
    [InlineData("""{"status":"Archived","version":1}""")]
    [InlineData("""{"status":99,"version":1}""")]
    public async Task Rejects_an_unknown_status(string json)
    {
        var lead = await SeedAsync("unknown-status");

        await AssertBadRequestAsync(await PatchRawAsync(lead.Id, json));

        Assert.Equal(LeadStatus.Contacted, (await LoadLeadAsync(lead.Id)).Status);
        Assert.Empty(await EntriesAsync());
    }

    [Theory]
    [InlineData("""{"status":"Qualified"}""", "version")]
    [InlineData("""{"version":1}""", "status")]
    public async Task Rejects_a_missing_field_with_validation_problem_details(string json, string field)
    {
        var lead = await SeedAsync("missing-field");

        var problem = await AssertBadRequestAsync(await PatchRawAsync(lead.Id, json));

        AssertFieldError(problem, field);
        Assert.Empty(await EntriesAsync());
    }

    [Fact]
    public async Task Rejects_a_stale_version_with_409_and_changes_nothing()
    {
        var lead = await SeedAsync("stale");
        using var client = factory.CreateClientAs();
        // Another write moves the version on: Maya logs a note.
        await client.PostAsJsonAsync($"/api/leads/{lead.Id}/activities", new { type = "Note", note = "Noted.", occurredAt = Now });
        var before = await LoadLeadAsync(lead.Id);

        var response = await PatchAsync(lead.Id, new { status = "Lost", version = lead.Version });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await BodyAsync(response);
        Assert.Equal(409, body.GetProperty("status").GetInt32());
        Assert.Equal("This lead changed since you loaded it.", body.GetProperty("title").GetString());
        var after = await LoadLeadAsync(lead.Id);
        Assert.Equal(LeadStatus.Contacted, after.Status);
        Assert.Equal(before.Version, after.Version);
        Assert.DoesNotContain(await EntriesAsync(), entry => entry.Type == ActivityType.StatusChange);
    }

    [Fact]
    public async Task A_stale_version_is_a_conflict_even_when_the_status_already_matches()
    {
        var lead = await SeedAsync("stale-same");
        using var client = factory.CreateClientAs();
        await client.PostAsJsonAsync($"/api/leads/{lead.Id}/activities", new { type = "Note", note = "Noted.", occurredAt = Now });

        var response = await PatchAsync(lead.Id, new { status = "Contacted", version = lead.Version });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Returns_not_found_problem_details_for_an_unknown_lead()
    {
        await factory.ResetAsync();

        var response = await PatchAsync(Guid.NewGuid(), new { status = "Qualified", version = 1 });

        await ProblemAssert.NotFoundAsync(response);
        Assert.Empty(await EntriesAsync());
    }

    [Fact]
    public async Task Allows_reopening_a_lost_lead()
    {
        var lead = await SeedAsync("reopen", LeadStatus.Lost);

        var response = await PatchAsync(lead.Id, new { status = "Contacted", version = lead.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(LeadStatus.Contacted, (await LoadLeadAsync(lead.Id)).Status);
        var entry = Assert.Single(await EntriesAsync());
        Assert.Equal(LeadStatus.Lost, entry.FromStatus);
        Assert.Equal(LeadStatus.Contacted, entry.ToStatus);
    }
}
