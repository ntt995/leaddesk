using System.Net;
using System.Text.Json;
using LeadDesk.Domain.Leads;
using LeadDesk.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadDesk.Api.Tests.Leads;

[Collection(ApiCollection.Name)]
public sealed class ListLeadsTests(LeadDeskApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static Lead NewLead(
        string externalRef, DateTimeOffset receivedAt, string? fullName = null, string phone = "+1 555 0100") =>
        Lead.Receive(externalRef, "test", fullName ?? $"Lead {externalRef}", phone, $"{externalRef}@example.com",
            "Teeth whitening", null, receivedAt, Now);

    /// <summary><paramref name="count"/> leads, one hour apart, newest first.</summary>
    private static Lead[] NewLeads(int count) =>
        Enumerable.Range(1, count).Select(i => NewLead($"lead-{i:00}", Now.AddHours(-i))).ToArray();

    private async Task<HttpResponseMessage> GetAsync(string query = "")
    {
        using var client = factory.CreateClientAs();
        return await client.GetAsync("/api/leads" + query);
    }

    private async Task<JsonElement> GetInboxAsync(string query = "")
    {
        var response = await GetAsync(query);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private static string[] Ids(JsonElement body) =>
        body.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetString()!).ToArray();

    private static string[] Ids(params Lead[] leads) => leads.Select(lead => lead.Id.ToString()).ToArray();

    private async Task SetLastActivityAsync(Lead lead, DateTimeOffset at)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LeadDeskDbContext>();
        await db.Leads.Where(row => row.Id == lead.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.LastActivityAt, at));
    }

    private static void AssertCounts(JsonElement body, int total, int withoutFollowUp)
    {
        Assert.Equal(total, body.GetProperty("totalCount").GetInt32());
        Assert.Equal(withoutFollowUp, body.GetProperty("withoutFollowUpCount").GetInt32());
    }

    [Fact]
    public async Task Returns_an_empty_first_page_when_there_are_no_leads()
    {
        await factory.ResetAsync();

        var body = await GetInboxAsync();

        Assert.Equal(
            """{"items":[],"page":1,"pageSize":10,"totalCount":0,"withoutFollowUpCount":0}""",
            body.GetRawText());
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
        Assert.Equal(expected, Ids(body));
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

    [Fact]
    public async Task Pages_keep_the_order_and_report_the_total()
    {
        var leads = NewLeads(12);
        await factory.ResetAsync(leads);

        var pages = new List<string>();
        for (var page = 1; page <= 3; page++)
        {
            var body = await GetInboxAsync($"?page={page}&pageSize=5");
            Assert.Equal(page, body.GetProperty("page").GetInt32());
            Assert.Equal(5, body.GetProperty("pageSize").GetInt32());
            AssertCounts(body, total: 12, withoutFollowUp: 12);
            pages.AddRange(Ids(body));
        }

        Assert.Equal(Ids(leads), pages);
    }

    [Fact]
    public async Task Last_page_holds_the_remainder()
    {
        var leads = NewLeads(12);
        await factory.ResetAsync(leads);

        var body = await GetInboxAsync("?page=3&pageSize=5");

        Assert.Equal(Ids(leads[10], leads[11]), Ids(body));
        AssertCounts(body, total: 12, withoutFollowUp: 12);
    }

    [Fact]
    public async Task A_page_past_the_end_is_empty_with_the_real_counts()
    {
        await factory.ResetAsync(NewLeads(3));

        var body = await GetInboxAsync("?page=2");

        Assert.Empty(Ids(body));
        Assert.Equal(2, body.GetProperty("page").GetInt32());
        AssertCounts(body, total: 3, withoutFollowUp: 3);
    }

    [Fact]
    public async Task Status_filter_returns_only_that_status_and_counts_follow_it()
    {
        var booked = NewLead("booked", Now.AddHours(-1));
        booked.ChangeStatus(LeadStatus.Booked, Now);
        var otherBooked = NewLead("booked-2", Now.AddHours(-2));
        otherBooked.ChangeStatus(LeadStatus.Booked, Now);
        var fresh = NewLead("new", Now.AddHours(-3));
        await factory.ResetAsync(booked, otherBooked, fresh);
        await SetLastActivityAsync(booked, Now);

        var body = await GetInboxAsync("?status=Booked");

        Assert.Equal(Ids(booked, otherBooked), Ids(body));
        AssertCounts(body, total: 2, withoutFollowUp: 1);
    }

    [Fact]
    public async Task An_empty_status_means_all_statuses()
    {
        var booked = NewLead("booked", Now.AddHours(-1));
        booked.ChangeStatus(LeadStatus.Booked, Now);
        await factory.ResetAsync(booked, NewLead("new", Now.AddHours(-2)));

        var body = await GetInboxAsync("?status=");

        AssertCounts(body, total: 2, withoutFollowUp: 2);
    }

    [Fact]
    public async Task Name_search_is_case_insensitive_and_matches_part_of_the_name()
    {
        var maria = NewLead("maria", Now.AddHours(-1), "Maria Gonzalez");
        var other = NewLead("other", Now.AddHours(-2), "Tom Baker");
        await factory.ResetAsync(maria, other);

        var body = await GetInboxAsync("?q=GONZ");

        Assert.Equal(Ids(maria), Ids(body));
        AssertCounts(body, total: 1, withoutFollowUp: 1);
    }

    [Theory]
    [InlineData("%", "100% Smile")]
    [InlineData("_", "Ann_Lee")]
    [InlineData("\\", "Back\\Slash")]
    public async Task Like_wildcards_in_the_search_match_only_literally(string search, string literalName)
    {
        var literal = NewLead("literal", Now.AddHours(-1), literalName);
        var plain = NewLead("plain", Now.AddHours(-2), "Plain Name");
        await factory.ResetAsync(literal, plain);

        var body = await GetInboxAsync("?q=" + Uri.EscapeDataString(search));

        Assert.Equal(Ids(literal), Ids(body));
    }

    [Fact]
    public async Task A_blank_search_applies_no_filter()
    {
        await factory.ResetAsync(NewLeads(3));

        var body = await GetInboxAsync("?q=%20%20");

        AssertCounts(body, total: 3, withoutFollowUp: 3);
    }

    [Theory]
    [InlineData("5550163")]
    [InlineData("555 0163")]
    [InlineData("(555) 01-63")]
    public async Task Phone_search_matches_the_digits_whatever_the_formatting(string search)
    {
        var match = NewLead("match", Now.AddHours(-1), phone: "+1 555 0163");
        var other = NewLead("other", Now.AddHours(-2), phone: "+1 555 0199");
        await factory.ResetAsync(match, other);

        var body = await GetInboxAsync("?q=" + Uri.EscapeDataString(search));

        Assert.Equal(Ids(match), Ids(body));
    }

    [Fact]
    public async Task A_search_with_letters_is_a_name_search_only()
    {
        var named = NewLead("named", Now.AddHours(-1), "Room 0163 Guest", phone: "+1 555 0100");
        var phoneOnly = NewLead("phone", Now.AddHours(-2), "Someone Else", phone: "+1 555 0163");
        await factory.ResetAsync(named, phoneOnly);

        var body = await GetInboxAsync("?q=" + Uri.EscapeDataString("Room 0163"));

        Assert.Equal(Ids(named), Ids(body));
    }

    [Fact]
    public async Task Status_and_search_combine()
    {
        var bookedMatch = NewLead("booked-match", Now.AddHours(-1), phone: "+1 555 0163");
        bookedMatch.ChangeStatus(LeadStatus.Booked, Now);
        var newMatch = NewLead("new-match", Now.AddHours(-2), phone: "+1 555 0163");
        var bookedOther = NewLead("booked-other", Now.AddHours(-3), phone: "+1 555 0199");
        bookedOther.ChangeStatus(LeadStatus.Booked, Now);
        await factory.ResetAsync(bookedMatch, newMatch, bookedOther);

        var body = await GetInboxAsync("?status=Booked&q=5550163");

        Assert.Equal(Ids(bookedMatch), Ids(body));
        AssertCounts(body, total: 1, withoutFollowUp: 1);
    }

    [Fact]
    public async Task Without_follow_up_count_covers_every_matching_lead_not_just_the_page()
    {
        var leads = NewLeads(12);
        await factory.ResetAsync(leads);
        await SetLastActivityAsync(leads[0], Now);
        await SetLastActivityAsync(leads[11], Now);

        var body = await GetInboxAsync("?pageSize=5");

        AssertCounts(body, total: 12, withoutFollowUp: 10);
    }

    [Theory]
    [InlineData("?status=Pending", "status")]
    [InlineData("?status=99", "status")]
    [InlineData("?page=0", "page")]
    [InlineData("?page=10001", "page")]
    [InlineData("?pageSize=0", "pageSize")]
    [InlineData("?pageSize=101", "pageSize")]
    public async Task Rejects_an_invalid_query_with_validation_problem_details(string query, string field)
    {
        await factory.ResetAsync();

        await AssertValidationProblemAsync(await GetAsync(query), field);
    }

    [Fact]
    public async Task Rejects_a_search_over_100_characters()
    {
        await factory.ResetAsync();
        var search = new string('a', 101);

        var problem = await AssertValidationProblemAsync(await GetAsync("?q=" + search), "q");

        Assert.DoesNotContain(search, problem.GetRawText());
    }

    [Fact]
    public async Task Accepts_a_search_of_exactly_100_characters()
    {
        await factory.ResetAsync();

        await GetInboxAsync("?q=" + new string('a', 100));
    }

    private static async Task<JsonElement> AssertValidationProblemAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Contains(
            problem.GetProperty("errors").EnumerateObject(),
            error => string.Equals(error.Name, field, StringComparison.OrdinalIgnoreCase));
        return problem;
    }
}
