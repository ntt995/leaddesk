using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;
using LeadDesk.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDesk.Api.Tests.Leads;

[Collection(ApiCollection.Name)]
public sealed class LogActivityTests(LeadDeskApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static Lead NewLead(string externalRef) =>
        Lead.Receive(externalRef, "test", $"Lead {externalRef}", "+1 555 0100", $"{externalRef}@example.com",
            "Teeth whitening", null, Now.AddDays(-1), Now);

    private async Task<HttpResponseMessage> PostAsync(Guid leadId, object body)
    {
        using var client = factory.CreateClientAs();
        return await client.PostAsJsonAsync($"/api/leads/{leadId}/activities", body);
    }

    private async Task<HttpResponseMessage> PostRawAsync(Guid leadId, string json)
    {
        using var client = factory.CreateClientAs();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PostAsync($"/api/leads/{leadId}/activities", content);
    }

    private async Task<T> QueryAsync<T>(Func<LeadDeskDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<LeadDeskDbContext>());
    }

    private Task<Lead> LoadLeadAsync(Guid id) =>
        QueryAsync(db => db.Leads.AsNoTracking().SingleAsync(lead => lead.Id == id));

    private Task<int> CountActivitiesAsync() => QueryAsync(db => db.Activities.CountAsync());

    private static async Task<JsonElement> AssertBadRequestAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
        Assert.Equal(400, body.GetProperty("status").GetInt32());
        return body;
    }

    private static void AssertFieldError(JsonElement problem, string field) =>
        Assert.Contains(
            problem.GetProperty("errors").EnumerateObject(),
            error => string.Equals(error.Name, field, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public async Task Creates_the_entry_and_returns_it_in_camel_case_with_a_trimmed_note_in_utc()
    {
        var lead = NewLead("created");
        await factory.ResetAsync(lead);
        var occurredAt = new DateTimeOffset(2026, 12, 5, 16, 20, 0, TimeSpan.FromHours(7));

        var response = await PostAsync(lead.Id, new { type = "Email", note = "  Sent the price guide.  ", occurredAt });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Null(response.Headers.Location);
        var item = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(
            ["authorName", "fromStatus", "id", "note", "occurredAt", "toStatus", "type"],
            item.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(JsonValueKind.Null, item.GetProperty("fromStatus").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("toStatus").ValueKind);
        Assert.Equal("Maya Chen", item.GetProperty("authorName").GetString());
        Assert.Equal("Email", item.GetProperty("type").GetString());
        Assert.Equal("Sent the price guide.", item.GetProperty("note").GetString());
        var returned = item.GetProperty("occurredAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.Zero, returned.Offset);
        Assert.Equal(occurredAt, returned);

        using var client = factory.CreateClientAs();
        var log = JsonDocument.Parse(await client.GetStringAsync($"/api/leads/{lead.Id}/activities")).RootElement;
        // The Email was the first contact, so the log also holds its status entry.
        Assert.Contains(
            item.GetProperty("id").GetString(),
            log.GetProperty("items").EnumerateArray().Select(listed => listed.GetProperty("id").GetString()));
    }

    [Fact]
    public async Task Takes_the_author_from_the_token_and_ignores_one_in_the_body()
    {
        var lead = NewLead("author");
        await factory.ResetAsync(lead);
        var bodyUser = Guid.CreateVersion7();

        using var client = factory.CreateClientAs(TestUser.Leo);
        var response = await client.PostAsJsonAsync($"/api/leads/{lead.Id}/activities", new
        {
            type = "Call",
            note = "Called back.",
            occurredAt = Now,
            createdByUserId = bodyUser,
            authorName = "Someone else",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Leo Martins", item.GetProperty("authorName").GetString());
        var stored = await QueryAsync(db =>
            db.Activities.AsNoTracking().SingleAsync(activity => activity.Type == ActivityType.Call));
        var leo = await QueryAsync(db => db.Users.AsNoTracking().SingleAsync(user => user.Subject == "kc-leo"));
        Assert.Equal(leo.Id, stored.CreatedByUserId);
        Assert.NotEqual(bodyUser, stored.CreatedByUserId);
    }

    [Fact]
    public async Task Sets_last_activity_from_null_and_a_note_leaves_status_new()
    {
        var lead = NewLead("first");
        await factory.ResetAsync(lead);
        var occurredAt = Now.AddMinutes(-40);

        var response = await PostAsync(lead.Id, new { type = "Note", note = "Prefers mornings.", occurredAt });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var stored = await LoadLeadAsync(lead.Id);
        Assert.Equal(occurredAt, stored.LastActivityAt);
        Assert.Equal(LeadStatus.New, stored.Status);
        Assert.True(stored.UpdatedAt > lead.UpdatedAt);
    }

    [Fact]
    public async Task A_later_activity_raises_last_activity()
    {
        var lead = NewLead("later");
        await factory.ResetAsync(lead);
        await PostAsync(lead.Id, new { type = "Call", note = "First.", occurredAt = Now.AddHours(-2) });

        await PostAsync(lead.Id, new { type = "Email", note = "Second.", occurredAt = Now.AddHours(-1) });

        Assert.Equal(Now.AddHours(-1), (await LoadLeadAsync(lead.Id)).LastActivityAt);
    }

    [Fact]
    public async Task A_backdated_activity_leaves_last_activity_and_updated_at_unchanged()
    {
        var lead = NewLead("backdated");
        await factory.ResetAsync(lead);
        await PostAsync(lead.Id, new { type = "Call", note = "Recent.", occurredAt = Now.AddHours(-1) });
        var before = await LoadLeadAsync(lead.Id);

        var response = await PostAsync(lead.Id, new { type = "Note", note = "Older.", occurredAt = Now.AddDays(-3) });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var after = await LoadLeadAsync(lead.Id);
        Assert.Equal(before.LastActivityAt, after.LastActivityAt);
        Assert.Equal(before.UpdatedAt, after.UpdatedAt);
        // The Call, its first-contact status entry, and the Note.
        Assert.Equal(3, await CountActivitiesAsync());
    }

    [Fact]
    public async Task Takes_created_at_from_the_server_clock_and_ignores_it_in_the_body()
    {
        var lead = NewLead("clock");
        await factory.ResetAsync(lead);
        var before = DateTimeOffset.UtcNow;

        var response = await PostAsync(lead.Id, new
        {
            type = "Call",
            note = "Called.",
            occurredAt = Now,
            createdAt = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero),
        });

        var after = DateTimeOffset.UtcNow;
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var createdAt = await QueryAsync(db => db.Activities
            .Where(activity => activity.Type == ActivityType.Call)
            .Select(activity => activity.CreatedAt)
            .SingleAsync());
        Assert.InRange(createdAt, before.AddSeconds(-1), after.AddSeconds(1));
    }

    public static TheoryData<string, string> InvalidBodies => new()
    {
        { """{"note":"Called.","occurredAt":"2026-12-05T09:20:00Z"}""", "type" },
        { """{"type":"Call","note":"   ","occurredAt":"2026-12-05T09:20:00Z"}""", "note" },
        { $$"""{"type":"Call","note":"{{new string('a', Activity.NoteMaxLength + 1)}}","occurredAt":"2026-12-05T09:20:00Z"}""", "note" },
        { """{"type":"Call","note":"Called."}""", "occurredAt" },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Rejects_an_invalid_field_with_validation_problem_details_and_writes_nothing(string json, string field)
    {
        var lead = NewLead("invalid");
        await factory.ResetAsync(lead);

        var problem = await AssertBadRequestAsync(await PostRawAsync(lead.Id, json));

        AssertFieldError(problem, field);
        Assert.Equal(0, await CountActivitiesAsync());
        Assert.Null((await LoadLeadAsync(lead.Id)).LastActivityAt);
    }

    [Theory]
    [InlineData("""{"type":"Fax","note":"Called.","occurredAt":"2026-12-05T09:20:00Z"}""")]
    [InlineData("""{"type":"Call","note":""")]
    public async Task Rejects_a_body_that_cannot_be_read_with_problem_details_and_writes_nothing(string json)
    {
        var lead = NewLead("unreadable");
        await factory.ResetAsync(lead);

        await AssertBadRequestAsync(await PostRawAsync(lead.Id, json));

        Assert.Equal(0, await CountActivitiesAsync());
    }

    [Theory]
    [InlineData("""{"type":"Fax","note":"Called.","occurredAt":"2026-12-05T09:20:00Z"}""")]
    [InlineData("""{"type":"Call","note":""")]
    public async Task Rejects_an_unreadable_body_with_400_when_minimal_apis_throw_on_bad_requests(string json)
    {
        // ThrowOnBadRequest is the Development default: binding failures throw instead of writing 400.
        await using var throwing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true)));
        var lead = NewLead("throwing");
        await factory.ResetAsync(lead);
        using var client = throwing.CreateClient();
        client.DefaultRequestHeaders.Authorization = LeadDeskApiFactory.Bearer(LeadDeskApiFactory.CreateToken(TestUser.Maya));
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await client.PostAsync($"/api/leads/{lead.Id}/activities", content);

        await AssertBadRequestAsync(response);
        Assert.Equal(0, await CountActivitiesAsync());
    }

    private Task<List<Activity>> StatusEntriesAsync(Guid leadId) =>
        QueryAsync(db => db.Activities.AsNoTracking()
            .Where(activity => activity.LeadId == leadId && activity.Type == ActivityType.StatusChange)
            .ToListAsync());

    [Fact]
    public async Task A_call_on_a_new_lead_moves_it_to_contacted_and_logs_one_status_entry()
    {
        var lead = NewLead("first-contact");
        await factory.ResetAsync(lead);
        var occurredAt = Now.AddMinutes(-40);

        var response = await PostAsync(lead.Id, new { type = "Call", note = "Left a voicemail.", occurredAt });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var stored = await LoadLeadAsync(lead.Id);
        Assert.Equal(LeadStatus.Contacted, stored.Status);
        var call = await QueryAsync(db => db.Activities.AsNoTracking()
            .SingleAsync(activity => activity.Type == ActivityType.Call));
        var entry = Assert.Single(await StatusEntriesAsync(lead.Id));
        Assert.Equal(LeadStatus.New, entry.FromStatus);
        Assert.Equal(LeadStatus.Contacted, entry.ToStatus);
        Assert.Equal("after first contact", entry.Note);
        Assert.Equal(call.CreatedByUserId, entry.CreatedByUserId);
        Assert.Equal(occurredAt, entry.OccurredAt);
    }

    [Fact]
    public async Task A_note_on_a_new_lead_leaves_it_new_without_a_status_entry()
    {
        var lead = NewLead("note-only");
        await factory.ResetAsync(lead);

        var response = await PostAsync(lead.Id, new { type = "Note", note = "Prefers mornings.", occurredAt = Now });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(LeadStatus.New, (await LoadLeadAsync(lead.Id)).Status);
        Assert.Empty(await StatusEntriesAsync(lead.Id));
    }

    [Fact]
    public async Task A_call_on_a_qualified_lead_leaves_its_status_unchanged()
    {
        var lead = NewLead("qualified");
        lead.ChangeStatus(LeadStatus.Qualified, Now);
        await factory.ResetAsync(lead);

        var response = await PostAsync(lead.Id, new { type = "Call", note = "Checked in.", occurredAt = Now });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(LeadStatus.Qualified, (await LoadLeadAsync(lead.Id)).Status);
        Assert.Empty(await StatusEntriesAsync(lead.Id));
    }

    [Fact]
    public async Task Parallel_first_contacts_log_exactly_one_status_entry()
    {
        var lead = NewLead("parallel");
        await factory.ResetAsync(lead);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
            PostAsync(lead.Id, new { type = "Call", note = $"Call {i}.", occurredAt = Now.AddMinutes(-i) })));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        Assert.Equal(LeadStatus.Contacted, (await LoadLeadAsync(lead.Id)).Status);
        Assert.Single(await StatusEntriesAsync(lead.Id));
        Assert.Equal(7, await CountActivitiesAsync());
    }

    [Fact]
    public async Task Rejects_a_status_change_type_and_writes_nothing()
    {
        var lead = NewLead("status-type");
        await factory.ResetAsync(lead);

        var problem = await AssertBadRequestAsync(
            await PostAsync(lead.Id, new { type = "StatusChange", note = "Moved.", occurredAt = Now }));

        AssertFieldError(problem, "type");
        Assert.Equal(0, await CountActivitiesAsync());
        var stored = await LoadLeadAsync(lead.Id);
        Assert.Equal(LeadStatus.New, stored.Status);
        Assert.Null(stored.LastActivityAt);
    }

    [Fact]
    public async Task Last_activity_comes_from_the_activity_and_never_from_its_status_entry()
    {
        var lead = NewLead("last-activity");
        await factory.ResetAsync(lead);
        var occurredAt = Now.AddDays(-2);

        await PostAsync(lead.Id, new { type = "Meeting", note = "Consultation.", occurredAt });

        var stored = await LoadLeadAsync(lead.Id);
        Assert.Equal(LeadStatus.Contacted, stored.Status);
        Assert.Equal(occurredAt, stored.LastActivityAt);
    }

    [Fact]
    public async Task Returns_not_found_problem_details_for_an_unknown_lead_and_writes_nothing()
    {
        await factory.ResetAsync();

        var response = await PostAsync(Guid.NewGuid(), new { type = "Call", note = "Called.", occurredAt = Now });

        await ProblemAssert.NotFoundAsync(response);
        Assert.Equal(0, await CountActivitiesAsync());
    }
}
