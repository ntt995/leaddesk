using LeadDesk.Domain.Leads;

namespace LeadDesk.Application.Leads;

/// <summary>One row of the lead inbox.</summary>
public sealed record InboxLead(
    Guid Id,
    string FullName,
    string Phone,
    string Email,
    string ServiceInterest,
    LeadStatus Status,
    DateTimeOffset ReceivedAt,
    DateTimeOffset? LastActivityAt);
