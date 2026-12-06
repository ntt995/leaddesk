using LeadDesk.Domain.Leads;

namespace LeadDesk.Domain.Tests.Leads;

public class LeadTests
{
    private static readonly DateTimeOffset ReceivedAt = new(2026, 12, 5, 9, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 31, 0, TimeSpan.Zero);

    private static Lead Receive(
        string externalRef = "bk-1",
        string source = "booking-platform",
        string fullName = "Jane Doe",
        string phone = "+1 555 0100",
        string email = "jane.doe@example.com",
        string serviceInterest = "Teeth whitening",
        string? message = "Hello") =>
        Lead.Receive(externalRef, source, fullName, phone, email, serviceInterest, message, ReceivedAt, Now);

    [Fact]
    public void Receive_starts_as_new_with_no_activity()
    {
        var lead = Receive();

        Assert.Equal(LeadStatus.New, lead.Status);
        Assert.Null(lead.LastActivityAt);
        Assert.NotEqual(Guid.Empty, lead.Id);
        Assert.Equal(7, lead.Id.Version);
    }

    [Fact]
    public void Receive_keeps_given_values_and_takes_timestamps_from_now()
    {
        var lead = Receive();

        Assert.Equal("bk-1", lead.ExternalRef);
        Assert.Equal("booking-platform", lead.Source);
        Assert.Equal("Jane Doe", lead.FullName);
        Assert.Equal("+1 555 0100", lead.Phone);
        Assert.Equal("jane.doe@example.com", lead.Email);
        Assert.Equal("Teeth whitening", lead.ServiceInterest);
        Assert.Equal("Hello", lead.Message);
        Assert.Equal(ReceivedAt, lead.ReceivedAt);
        Assert.Equal(Now, lead.CreatedAt);
        Assert.Equal(Now, lead.UpdatedAt);
    }

    [Fact]
    public void Receive_allows_missing_message()
    {
        Assert.Null(Receive(message: null).Message);
    }

    public static TheoryData<string> RequiredFields =>
        ["externalRef", "source", "fullName", "phone", "email", "serviceInterest"];

    [Theory]
    [MemberData(nameof(RequiredFields))]
    public void Receive_rejects_blank_required_value(string field)
    {
        Assert.ThrowsAny<ArgumentException>(() => field switch
        {
            "externalRef" => Receive(externalRef: " "),
            "source" => Receive(source: ""),
            "fullName" => Receive(fullName: " "),
            "phone" => Receive(phone: ""),
            "email" => Receive(email: " "),
            "serviceInterest" => Receive(serviceInterest: ""),
            _ => throw new InvalidOperationException(field),
        });
    }

    [Fact]
    public void ChangeStatus_returns_the_previous_status_and_updates_status_and_updated_at()
    {
        var lead = Receive();
        var later = Now.AddHours(1);

        var previous = lead.ChangeStatus(LeadStatus.Qualified, later);

        Assert.Equal(LeadStatus.New, previous);
        Assert.Equal(LeadStatus.Qualified, lead.Status);
        Assert.Equal(later, lead.UpdatedAt);
    }

    [Fact]
    public void ChangeStatus_rejects_going_back_to_new()
    {
        var lead = Receive();
        lead.ChangeStatus(LeadStatus.Contacted, Now);

        Assert.Throws<ArgumentException>(() => lead.ChangeStatus(LeadStatus.New, Now.AddHours(1)));
        Assert.Equal(LeadStatus.Contacted, lead.Status);
    }

    [Fact]
    public void ChangeStatus_rejects_an_undefined_status()
    {
        var lead = Receive();

        Assert.ThrowsAny<ArgumentException>(() => lead.ChangeStatus((LeadStatus)99, Now));
        Assert.Equal(LeadStatus.New, lead.Status);
    }

    [Fact]
    public void ChangeStatus_allows_reopening_a_lost_lead()
    {
        var lead = Receive();
        lead.ChangeStatus(LeadStatus.Lost, Now);

        var previous = lead.ChangeStatus(LeadStatus.Contacted, Now.AddDays(1));

        Assert.Equal(LeadStatus.Lost, previous);
        Assert.Equal(LeadStatus.Contacted, lead.Status);
    }
}
