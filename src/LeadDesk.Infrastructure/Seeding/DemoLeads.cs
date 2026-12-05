using LeadDesk.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace LeadDesk.Infrastructure.Seeding;

/// <summary>Fake demo leads. Every name, phone and email here is invented.</summary>
internal static class DemoLeads
{
    private static readonly (string Name, string Phone, string Email, string Service, string? Message, double HoursAgo)[] Leads =
    [
        ("Amelia Hart", "+1 555 0142", "amelia.hart@example.com", "Teeth whitening", "Is whitening safe with sensitive teeth?", 0.2),
        ("Daniel Okafor", "+1 555 0117", "daniel.okafor@example.com", "Invisalign consultation", null, 1),
        ("Priya Raman", "+1 555 0163", "priya.raman@example.com", "Dental implant", "I lost a lower molar last year. Weekday mornings suit me best.", 3),
        ("Grace Liu", "+1 555 0188", "grace.liu@example.com", "Porcelain veneers", null, 17),
        ("Tomás Silva", "+1 555 0124", "tomas.silva@example.com", "Check-up and clean", "First visit in a few years.", 23),
        ("Mohammed Haddad", "+1 555 0131", "mohammed.haddad@example.com", "Emergency appointment", "Cracked tooth, quite painful.", 44),
        ("Sofia Rossi", "+1 555 0109", "sofia.rossi@example.com", "Children's check-up", "For my two kids, aged 6 and 9.", 72),
        ("Ethan Brooks", "+1 555 0176", "ethan.brooks@example.com", "Root canal treatment", null, 118),
        ("Hana Sato", "+1 555 0155", "hana.sato@example.com", "Teeth whitening", null, 141),
        ("Lucas Meyer", "+1 555 0192", "lucas.meyer@example.com", "Invisalign consultation", "Do you offer payment plans?", 192),
        ("Chloe Martin", "+1 555 0138", "chloe.martin@example.com", "Check-up and clean", null, 260),
        ("Omar Farouk", "+1 555 0171", "omar.farouk@example.com", "Dental implant", "Looking for a second opinion.", 330),
    ];

    public static IEnumerable<Lead> Create(DateTimeOffset now) =>
        Leads.Select((lead, index) => Lead.Receive(
            externalRef: $"seed-{index + 1:000}",
            source: "seed",
            fullName: lead.Name,
            phone: lead.Phone,
            email: lead.Email,
            serviceInterest: lead.Service,
            message: lead.Message,
            receivedAt: now.AddHours(-lead.HoursAgo),
            now: now));

    public static async Task SeedAsync(DbContext context, TimeProvider clock, CancellationToken cancellationToken)
    {
        var leads = context.Set<Lead>();
        if (await leads.AnyAsync(cancellationToken))
        {
            return;
        }

        leads.AddRange(Create(clock.GetUtcNow()));
        await context.SaveChangesAsync(cancellationToken);
    }

    public static void Seed(DbContext context, TimeProvider clock)
    {
        var leads = context.Set<Lead>();
        if (leads.Any())
        {
            return;
        }

        leads.AddRange(Create(clock.GetUtcNow()));
        context.SaveChanges();
    }
}
