using System.Net;
using System.Text.Json;
using LeadDesk.Domain.Leads;

namespace LeadDesk.Api.Tests.Leads;

[Collection(ApiCollection.Name)]
public sealed class ListLeadsTests(LeadDeskApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static Lead NewLead(string externalRef, DateTimeOffset receivedAt) =>
        Lead.Receive(externalRef, "test", $"Lead {externalRef}", "+1 555 0100", $"{externalRef}@example.com",
            "Teeth whitening", null, receivedAt, Now);

    private async Task<JsonElement> GetInboxAsync()
    {
        using var client = factory.CreateClientAs();
        var response = await client.GetAsync("/api/leads");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    [Fact]
    public async Task Returns_empty_items_when_there_are_no_leads()
    {
        await factory.ResetAsync();

        var body = await GetInboxAsync();

        Assert.Equal("""{"items":[]}""", body.GetRawText());
    }

    [Fact]
    public async Task Returns_leads_newest_first_with_id_as_tie_break()
    {
        var oldest = NewLead("a", Now.AddHours(-3));
        var tiedOne = NewLead("b", Now.AddHours(-1));
        var tiedTwo = NewLead("c", Now.AddHours(-1));
        await factory.ResetAsync(oldest, tiedOne, tiedTwo);

        var body = await GetInboxAsync();

        // PostgreSQL orders uuids by their canonical string form.
        var tied = new[] { tiedOne.Id, tiedTwo.Id }
            .OrderByDescending(id => id.ToString(), StringComparer.Ordinal);
        var expected = tied.Append(oldest.Id).Select(id => id.ToString()).ToArray();
        var actual = body.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetString()).ToArray();
        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task Returns_the_inbox_fields_in_camel_case_with_status_as_text()
    {
        var lead = NewLead("fields", Now.AddMinutes(-30));
        await factory.ResetAsync(lead);

        var item = Assert.Single((await GetInboxAsync()).GetProperty("items").EnumerateArray());

        Assert.Equal(
            ["email", "fullName", "id", "lastActivityAt", "phone", "receivedAt", "serviceInterest", "status"],
            item.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(lead.Id.ToString(), item.GetProperty("id").GetString());
        Assert.Equal("Lead fields", item.GetProperty("fullName").GetString());
        Assert.Equal("+1 555 0100", item.GetProperty("phone").GetString());
        Assert.Equal("fields@example.com", item.GetProperty("email").GetString());
        Assert.Equal("Teeth whitening", item.GetProperty("serviceInterest").GetString());
        Assert.Equal("New", item.GetProperty("status").GetString());
        Assert.Equal(Now.AddMinutes(-30), item.GetProperty("receivedAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("lastActivityAt").ValueKind);
    }
}
