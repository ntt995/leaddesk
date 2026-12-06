using System.ComponentModel.DataAnnotations;

namespace LeadDesk.Simulator.Tests;

public sealed class SampleLeadsTests
{
    // The intake API's limits (ReceiveLeadRequest). The simulator is an outside client, so it repeats them.
    [Fact]
    public void Generates_leads_the_intake_api_accepts_with_unique_external_refs()
    {
        var samples = new SampleLeads(new Random(42));
        var email = new EmailAddressAttribute();

        var leads = Enumerable.Range(0, 200).Select(_ => samples.Next()).ToList();

        Assert.Equal(leads.Count, leads.Select(lead => lead.ExternalRef).Distinct(StringComparer.Ordinal).Count());
        Assert.All(leads, lead =>
        {
            AssertNonBlankWithin(lead.ExternalRef, 100);
            AssertNonBlankWithin(lead.Source, 50);
            AssertNonBlankWithin(lead.FullName, 200);
            AssertNonBlankWithin(lead.Phone, 50);
            AssertNonBlankWithin(lead.Email, 254);
            AssertNonBlankWithin(lead.ServiceInterest, 200);
            Assert.True(lead.Message is null || lead.Message.Length <= 2000);
            Assert.True(email.IsValid(lead.Email), lead.Email);
            Assert.EndsWith("@example.com", lead.Email, StringComparison.Ordinal);
            Assert.StartsWith("+1 555 01", lead.Phone, StringComparison.Ordinal);
            Assert.StartsWith("sim-", lead.ExternalRef, StringComparison.Ordinal);
        });
        Assert.Contains(leads, lead => lead.Message is null);
        Assert.Contains(leads, lead => lead.Message is not null);
    }

    private static void AssertNonBlankWithin(string value, int maxLength)
    {
        Assert.False(string.IsNullOrWhiteSpace(value));
        Assert.InRange(value.Length, 1, maxLength);
    }
}
