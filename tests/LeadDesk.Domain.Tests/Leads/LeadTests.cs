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
}
