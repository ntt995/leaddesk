using System.Net;
using System.Text.Json;
using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;

namespace LeadDesk.Api.Tests.Leads;

[Collection(ApiCollection.Name)]
public sealed class ListActivitiesTests(LeadDeskApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static Lead NewLead(string externalRef) =>
        Lead.Receive(externalRef, "test", $"Lead {externalRef}", "+1 555 0100", $"{externalRef}@example.com",
            "Teeth whitening", null, Now.AddDays(-1), Now);

    private static Activity NewActivity(Lead lead, DateTimeOffset occurredAt, ActivityType type = ActivityType.Call) =>
        Activity.Record(lead.Id, type, $"Note at {occurredAt:O}", occurredAt, Now);

    private async Task<JsonElement> GetActivitiesAsync(Guid leadId)
    {
        using var client = factory.CreateClient();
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
        await factory.ResetAsync(lead, other);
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
        await factory.ResetAsync(lead);
        var activity = Activity.Record(lead.Id, ActivityType.Email, "Sent the price guide.", Now.AddMinutes(-40), Now);
        await factory.AddActivitiesAsync(activity);

        var item = Assert.Single((await GetActivitiesAsync(lead.Id)).GetProperty("items").EnumerateArray());

        Assert.Equal(
            ["id", "note", "occurredAt", "type"],
            item.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(activity.Id.ToString(), item.GetProperty("id").GetString());
        Assert.Equal("Email", item.GetProperty("type").GetString());
        Assert.Equal("Sent the price guide.", item.GetProperty("note").GetString());
        Assert.Equal(Now.AddMinutes(-40), item.GetProperty("occurredAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Returns_not_found_problem_details_for_an_unknown_lead()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/leads/{Guid.NewGuid()}/activities");

        await ProblemAssert.NotFoundAsync(response);
    }
}
