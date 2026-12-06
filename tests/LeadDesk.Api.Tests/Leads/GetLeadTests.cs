using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LeadDesk.Domain.Leads;

namespace LeadDesk.Api.Tests.Leads;

[Collection(ApiCollection.Name)]
public sealed class GetLeadTests(LeadDeskApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Returns_every_detail_field_in_camel_case_with_status_as_text()
    {
        var lead = Lead.Receive("ext-1", "booking", "Priya Raman", "+1 555 0163", "priya@example.com",
            "Dental implant", "Weekday mornings\nsuit me best.", Now.AddHours(-3), Now);
        await factory.ResetAsync(lead);
        using var client = factory.CreateClientAs();

        var response = await client.GetAsync($"/api/leads/{lead.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(
            ["email", "externalRef", "fullName", "id", "lastActivityAt", "message", "phone", "receivedAt",
                "serviceInterest", "source", "status", "version"],
            body.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(lead.Id.ToString(), body.GetProperty("id").GetString());
        Assert.Equal("ext-1", body.GetProperty("externalRef").GetString());
        Assert.Equal("booking", body.GetProperty("source").GetString());
        Assert.Equal("Priya Raman", body.GetProperty("fullName").GetString());
        Assert.Equal("+1 555 0163", body.GetProperty("phone").GetString());
        Assert.Equal("priya@example.com", body.GetProperty("email").GetString());
        Assert.Equal("Dental implant", body.GetProperty("serviceInterest").GetString());
        Assert.Equal("Weekday mornings\nsuit me best.", body.GetProperty("message").GetString());
        Assert.Equal("New", body.GetProperty("status").GetString());
        Assert.Equal(Now.AddHours(-3), body.GetProperty("receivedAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("lastActivityAt").ValueKind);
        Assert.Equal(JsonValueKind.Number, body.GetProperty("version").ValueKind);
    }

    [Fact]
    public async Task Returns_a_version_that_changes_after_a_write_to_the_lead()
    {
        var lead = Lead.Receive("ext-3", "booking", "Sam Ortiz", "+1 555 0180", "sam@example.com",
            "Teeth whitening", null, Now, Now);
        await factory.ResetAsync(lead);
        using var client = factory.CreateClientAs();
        var before = JsonDocument.Parse(await client.GetStringAsync($"/api/leads/{lead.Id}")).RootElement
            .GetProperty("version").GetUInt32();

        await client.PostAsJsonAsync($"/api/leads/{lead.Id}/activities", new { type = "Note", note = "Noted.", occurredAt = Now });

        var after = JsonDocument.Parse(await client.GetStringAsync($"/api/leads/{lead.Id}")).RootElement
            .GetProperty("version").GetUInt32();
        Assert.NotEqual(before, after);
    }

    [Fact]
    public async Task Returns_null_message_when_the_enquiry_had_none()
    {
        var lead = Lead.Receive("ext-2", "booking", "Grace Liu", "+1 555 0170", "grace@example.com",
            "Porcelain veneers", null, Now, Now);
        await factory.ResetAsync(lead);
        using var client = factory.CreateClientAs();

        var body = JsonDocument.Parse(await client.GetStringAsync($"/api/leads/{lead.Id}")).RootElement;

        Assert.Equal(JsonValueKind.Null, body.GetProperty("message").ValueKind);
    }

    [Fact]
    public async Task Returns_not_found_problem_details_for_an_unknown_lead()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClientAs();

        var response = await client.GetAsync($"/api/leads/{Guid.NewGuid()}");

        await ProblemAssert.NotFoundAsync(response);
    }

    [Fact]
    public async Task Returns_not_found_problem_details_for_an_id_that_is_not_a_uuid()
    {
        using var client = factory.CreateClientAs();

        var response = await client.GetAsync("/api/leads/not-a-guid");

        await ProblemAssert.NotFoundAsync(response);
    }
}
