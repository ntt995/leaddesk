using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;
using LeadDesk.Domain.Users;

namespace LeadDesk.Api.Tests.Leads;

[Collection(ApiCollection.Name)]
public sealed class ListActivitiesTests(LeadDeskApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static Lead NewLead(string externalRef) =>
        Lead.Receive(externalRef, "test", $"Lead {externalRef}", "+1 555 0100", $"{externalRef}@example.com",
            "Teeth whitening", null, Now.AddDays(-1), Now);

    private static readonly User Maya = User.Register("kc-maya", "Maya Chen", "maya.chen@example.com");
    private static readonly User Leo = User.Register("kc-leo", "Leo Martins", null);

    private static Activity NewActivity(
        Lead lead, DateTimeOffset occurredAt, ActivityType type = ActivityType.Call, User? author = null) =>
        Activity.Record(lead.Id, type, $"Note at {occurredAt:O}", occurredAt, (author ?? Maya).Id, Now);

    /// <summary>Resets the database to <paramref name="leads"/> plus the two test authors.</summary>
    private async Task ResetAsync(params Lead[] leads)
    {
        await factory.ResetAsync(leads);
        await factory.AddUsersAsync(Maya, Leo);
    }

    private async Task<JsonElement> GetActivitiesAsync(Guid leadId)
    {
        using var client = factory.CreateClientAs();
        var response = await client.GetAsync($"/api/leads/{leadId}/activities");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    [Fact]
    public async Task Returns_empty_items_for_a_lead_without_activities()
    {
        var lead = NewLead("quiet");
        await factory.ResetAsync(lead);

        var body = await GetActivitiesAsync(lead.Id);

        Assert.Equal("""{"items":[]}""", body.GetRawText());
    }

    [Fact]
    public async Task Returns_only_this_leads_activities_newest_first_with_id_as_tie_break()
    {
        var lead = NewLead("busy");
        var other = NewLead("other");
        await ResetAsync(lead, other);
        var oldest = NewActivity(lead, Now.AddHours(-5));
        var tiedOne = NewActivity(lead, Now.AddHours(-1));
        var tiedTwo = NewActivity(lead, Now.AddHours(-1));
        var otherLeads = NewActivity(other, Now);
        await factory.AddActivitiesAsync(oldest, tiedOne, tiedTwo, otherLeads);

        var body = await GetActivitiesAsync(lead.Id);

        // PostgreSQL orders uuids by their canonical string form.
        Guid[] tiedIds = [tiedOne.Id, tiedTwo.Id];
        var tied = tiedIds.OrderByDescending(id => id.ToString(), StringComparer.Ordinal);
        var expected = tied.Append(oldest.Id).Select(id => id.ToString()).ToArray();
        var actual = body.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetString()).ToArray();
        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task Returns_the_entry_fields_in_camel_case_with_type_as_text()
    {
        var lead = NewLead("fields");
        await ResetAsync(lead);
        var activity = Activity.Record(lead.Id, ActivityType.Email, "Sent the price guide.", Now.AddMinutes(-40), Maya.Id, Now);
        await factory.AddActivitiesAsync(activity);

        var item = Assert.Single((await GetActivitiesAsync(lead.Id)).GetProperty("items").EnumerateArray());

        Assert.Equal(
            ["authorName", "fromStatus", "id", "note", "occurredAt", "toStatus", "type"],
            item.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(JsonValueKind.Null, item.GetProperty("fromStatus").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("toStatus").ValueKind);
        Assert.Equal(activity.Id.ToString(), item.GetProperty("id").GetString());
        Assert.Equal("Maya Chen", item.GetProperty("authorName").GetString());
        Assert.Equal("Email", item.GetProperty("type").GetString());
        Assert.Equal("Sent the price guide.", item.GetProperty("note").GetString());
        Assert.Equal(Now.AddMinutes(-40), item.GetProperty("occurredAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Returns_a_status_entrys_from_and_to_statuses_as_text()
    {
        var lead = NewLead("status-entry");
        await ResetAsync(lead);
        var entry = Activity.RecordStatusChange(
            lead.Id, LeadStatus.Contacted, LeadStatus.Qualified, null, Now.AddMinutes(-5), Leo.Id, Now);
        await factory.AddActivitiesAsync(entry);

        var item = Assert.Single((await GetActivitiesAsync(lead.Id)).GetProperty("items").EnumerateArray());

        Assert.Equal(entry.Id.ToString(), item.GetProperty("id").GetString());
        Assert.Equal("StatusChange", item.GetProperty("type").GetString());
        Assert.Equal("Contacted", item.GetProperty("fromStatus").GetString());
        Assert.Equal("Qualified", item.GetProperty("toStatus").GetString());
        Assert.Equal("", item.GetProperty("note").GetString());
        Assert.Equal("Leo Martins", item.GetProperty("authorName").GetString());
    }

    [Fact]
    public async Task Sorts_the_first_contact_status_entry_above_the_same_time_call()
    {
        using var client = factory.CreateClientAs();
        var occurredAt = Now.AddMinutes(-30);

        // Several rounds: ids drawn in one millisecond are otherwise random in order.
        for (var round = 0; round < 5; round++)
        {
            var lead = NewLead($"sorted-{round}");
            await factory.ResetAsync(lead);
            var posted = await client.PostAsJsonAsync(
                $"/api/leads/{lead.Id}/activities", new { type = "Call", note = "Called.", occurredAt });
            Assert.Equal(HttpStatusCode.Created, posted.StatusCode);

            var types = (await GetActivitiesAsync(lead.Id)).GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("type").GetString());

            Assert.Equal(["StatusChange", "Call"], types);
        }
    }

    [Fact]
    public async Task Names_each_entrys_own_author()
    {
        var lead = NewLead("authors");
        await ResetAsync(lead);
        var byMaya = NewActivity(lead, Now.AddHours(-2), author: Maya);
        var byLeo = NewActivity(lead, Now.AddHours(-1), author: Leo);
        await factory.AddActivitiesAsync(byMaya, byLeo);

        var items = (await GetActivitiesAsync(lead.Id)).GetProperty("items").EnumerateArray()
            .Select(item => (item.GetProperty("id").GetString(), item.GetProperty("authorName").GetString()));

        Assert.Equal([(byLeo.Id.ToString(), "Leo Martins"), (byMaya.Id.ToString(), "Maya Chen")], items);
    }

    [Fact]
    public async Task Returns_not_found_problem_details_for_an_unknown_lead()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClientAs();

        var response = await client.GetAsync($"/api/leads/{Guid.NewGuid()}/activities");

        await ProblemAssert.NotFoundAsync(response);
    }
}
