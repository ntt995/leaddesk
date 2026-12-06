namespace LeadDesk.Simulator;

/// <summary>Fake enquiries. Every name, phone and email here is invented.</summary>
public sealed class SampleLeads(Random random)
{
    private static readonly string[] FirstNames =
        ["Ava", "Noah", "Mila", "Leon", "Zara", "Felix", "Nora", "Kai", "Elena", "Ravi", "Ines", "Jonas"];

    private static readonly string[] LastNames =
        ["Lindqvist", "Okoro", "Petrova", "Nakamura", "Duarte", "Fischer", "Mensah", "Kowalski", "Haddad", "Ortega"];

    private static readonly string[] Services =
    [
        "Teeth whitening", "Invisalign consultation", "Dental implant", "Porcelain veneers", "Check-up and clean",
        "Emergency appointment", "Children's check-up", "Root canal treatment",
    ];

    private static readonly string?[] Messages =
    [
        null,
        null,
        "Weekday mornings suit me best.",
        "Do you offer payment plans?",
        "It has been a few years since my last visit.",
        "Could someone call me back after 5pm?",
    ];

    public SampleLead Next()
    {
        var first = Pick(FirstNames);
        var last = Pick(LastNames);
        return new SampleLead(
            ExternalRef: "sim-" + Guid.NewGuid().ToString("N"),
            Source: "booking-platform",
            FullName: $"{first} {last}",
            Phone: $"+1 555 01{random.Next(100):00}",
            Email: $"{first}.{last}@example.com".ToLowerInvariant(),
            ServiceInterest: Pick(Services),
            Message: Pick(Messages));
    }

    private T Pick<T>(T[] items) => items[random.Next(items.Length)];
}
