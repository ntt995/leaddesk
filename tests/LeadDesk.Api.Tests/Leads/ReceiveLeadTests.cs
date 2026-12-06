using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LeadDesk.Domain.Leads;
using LeadDesk.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDesk.Api.Tests.Leads;

[Collection(ApiCollection.Name)]
public sealed class ReceiveLeadTests(LeadDeskApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static Dictionary<string, object?> ValidBody(string externalRef = "bp-1001") => new()
    {
        ["externalRef"] = externalRef,
        ["source"] = "booking-platform",
        ["fullName"] = "Iris Novak",
        ["phone"] = "+1 555 0151",
        ["email"] = "iris.novak@example.com",
        ["serviceInterest"] = "Teeth whitening",
        ["message"] = "Evenings work best.",
    };

    private async Task<HttpResponseMessage> PostAsync(object body)
    {
        using var client = factory.CreateClientAs(TestUser.BookingPlatform);
        return await client.PostAsJsonAsync("/api/leads", body);
    }

    private async Task<HttpResponseMessage> PostRawAsync(string json)
    {
        using var client = factory.CreateClientAs(TestUser.BookingPlatform);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PostAsync("/api/leads", content);
    }

    private async Task<T> QueryAsync<T>(Func<LeadDeskDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<LeadDeskDbContext>());
    }

    private Task<List<Lead>> LoadLeadsAsync() => QueryAsync(db => db.Leads.AsNoTracking().ToListAsync());

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    [Fact]
    public async Task Creates_a_new_lead_and_returns_201_with_its_id_and_location()
    {
        await factory.ResetAsync();

        var response = await PostAsync(ValidBody());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(["externalRef", "id"], body.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal("bp-1001", body.GetProperty("externalRef").GetString());
        Assert.Equal($"/api/leads/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal(id, Assert.Single(await LoadLeadsAsync()).Id);
    }

    [Fact]
    public async Task Stores_the_lead_as_new_received_now_with_trimmed_values()
    {
        await factory.ResetAsync();
        var body = ValidBody("  bp-trim  ");
        body["source"] = " booking-platform ";
        body["fullName"] = "  Iris Novak ";
        body["phone"] = " +1 555 0151 ";
        body["email"] = " iris.novak@example.com ";
        body["serviceInterest"] = " Teeth whitening ";
        body["message"] = "  Evenings work best.  ";

        var before = DateTimeOffset.UtcNow;
        var response = await PostAsync(body);
        var after = DateTimeOffset.UtcNow;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var lead = Assert.Single(await LoadLeadsAsync());
        Assert.Equal("bp-trim", lead.ExternalRef);
        Assert.Equal("booking-platform", lead.Source);
        Assert.Equal("Iris Novak", lead.FullName);
        Assert.Equal("+1 555 0151", lead.Phone);
        Assert.Equal("iris.novak@example.com", lead.Email);
        Assert.Equal("Teeth whitening", lead.ServiceInterest);
        Assert.Equal("Evenings work best.", lead.Message);
        Assert.Equal(LeadStatus.New, lead.Status);
        Assert.Null(lead.LastActivityAt);
        Assert.InRange(lead.ReceivedAt, before.AddMilliseconds(-1), after.AddMilliseconds(1));
        Assert.Equal(lead.ReceivedAt, lead.CreatedAt);
        Assert.Equal(0, await QueryAsync(db => db.Activities.CountAsync()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Stores_a_missing_or_blank_message_as_null(string? message)
    {
        await factory.ResetAsync();
        var body = ValidBody();
        body["message"] = message;

        var response = await PostAsync(body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(Assert.Single(await LoadLeadsAsync()).Message);
    }

    [Fact]
    public async Task Ignores_server_owned_fields_in_the_body()
    {
        await factory.ResetAsync();
        var body = ValidBody();
        var forgedId = Guid.NewGuid();
        body["id"] = forgedId;
        body["status"] = "Booked";
        body["receivedAt"] = Now.AddYears(-1);
        body["lastActivityAt"] = Now;

        var response = await PostAsync(body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var lead = Assert.Single(await LoadLeadsAsync());
        Assert.NotEqual(forgedId, lead.Id);
        Assert.Equal(LeadStatus.New, lead.Status);
        Assert.True(lead.ReceivedAt > Now.AddYears(-1).AddDays(1));
        Assert.Null(lead.LastActivityAt);
    }

    [Fact]
    public async Task The_new_lead_tops_the_inbox_without_follow_up()
    {
        var older = Lead.Receive("older", "seed", "Older Lead", "+1 555 0100", "older@example.com",
            "Check-up and clean", null, Now.AddDays(-1), Now);
        await factory.ResetAsync(older);

        var created = await ReadJsonAsync(await PostAsync(ValidBody()));

        using var maya = factory.CreateClientAs(TestUser.Maya);
        var inbox = await ReadJsonAsync(await maya.GetAsync("/api/leads"));
        var first = inbox.GetProperty("items")[0];
        Assert.Equal(created.GetProperty("id").GetGuid(), first.GetProperty("id").GetGuid());
        Assert.Equal("New", first.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("lastActivityAt").ValueKind);
        Assert.Equal(2, inbox.GetProperty("withoutFollowUpCount").GetInt32());
    }

    [Fact]
    public async Task A_repeat_returns_200_with_the_same_lead_and_changes_nothing()
    {
        await factory.ResetAsync();
        var first = await ReadJsonAsync(await PostAsync(ValidBody()));
        var stored = Assert.Single(await LoadLeadsAsync());

        var changed = ValidBody();
        changed["fullName"] = "Someone Else";
        changed["phone"] = "+1 555 0199";
        changed["message"] = null;
        var response = await PostAsync(changed);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
        var repeat = await ReadJsonAsync(response);
        Assert.Equal(first.GetProperty("id").GetGuid(), repeat.GetProperty("id").GetGuid());
        Assert.Equal("bp-1001", repeat.GetProperty("externalRef").GetString());
        var after = Assert.Single(await LoadLeadsAsync());
        Assert.Equal(stored.FullName, after.FullName);
        Assert.Equal(stored.Phone, after.Phone);
        Assert.Equal(stored.Message, after.Message);
        Assert.Equal(stored.UpdatedAt, after.UpdatedAt);
        Assert.Equal(stored.Version, after.Version);
    }

    [Fact]
    public async Task External_refs_match_exactly_and_case_sensitively()
    {
        await factory.ResetAsync();

        var lower = await PostAsync(ValidBody("bp-case"));
        var upper = await PostAsync(ValidBody("BP-CASE"));
        var padded = await PostAsync(ValidBody(" bp-case "));

        Assert.Equal(HttpStatusCode.Created, lower.StatusCode);
        Assert.Equal(HttpStatusCode.Created, upper.StatusCode);
        Assert.Equal(HttpStatusCode.OK, padded.StatusCode);
        Assert.Equal(2, (await LoadLeadsAsync()).Count);
    }

    [Fact]
    public async Task Concurrent_posts_of_one_external_ref_store_one_lead()
    {
        await factory.ResetAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => PostAsync(ValidBody("bp-race"))));

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
        Assert.Equal(9, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        var ids = await Task.WhenAll(responses.Select(async response =>
            (await ReadJsonAsync(response)).GetProperty("id").GetGuid()));
        var lead = Assert.Single(await LoadLeadsAsync());
        Assert.All(ids, id => Assert.Equal(lead.Id, id));
    }

    public static TheoryData<string, object?> InvalidFields => new()
    {
        { "externalRef", null },
        { "externalRef", "  " },
        { "externalRef", new string('r', 101) },
        { "source", null },
        { "source", "" },
        { "source", new string('s', 51) },
        { "fullName", null },
        { "fullName", "\t" },
        { "fullName", new string('n', 201) },
        { "phone", null },
        { "phone", " " },
        { "phone", new string('5', 51) },
        { "email", null },
        { "email", " " },
        { "email", "not-an-email" },
        { "email", new string('e', 245) + "@example.com" },
        { "serviceInterest", null },
        { "serviceInterest", "  " },
        { "serviceInterest", new string('v', 201) },
        { "message", new string('m', 2001) },
    };

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public async Task Rejects_an_invalid_field_with_400_and_stores_nothing(string field, object? value)
    {
        await factory.ResetAsync();
        var body = ValidBody();
        if (value is null) body.Remove(field);
        else body[field] = value;

        var response = await PostAsync(body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await ReadJsonAsync(response);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Contains(
            problem.GetProperty("errors").EnumerateObject(),
            error => string.Equals(error.Name, field, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(await LoadLeadsAsync());
    }

    [Fact]
    public async Task Rejects_a_malformed_body_with_400_and_stores_nothing()
    {
        await factory.ResetAsync();

        var response = await PostRawAsync("{ \"externalRef\": ");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Empty(await LoadLeadsAsync());
    }
}
