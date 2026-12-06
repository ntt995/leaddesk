using LeadDesk.Domain.Leads;

namespace LeadDesk.Application.Leads;

/// <summary>Everything about one lead, for the details view.</summary>
public sealed record LeadDetails(
    Guid Id,
    string ExternalRef,
    string Source,
    string FullName,
    string Phone,
    string Email,
    string ServiceInterest,
    string? Message,
    LeadStatus Status,
    DateTimeOffset ReceivedAt,
    DateTimeOffset? LastActivityAt);
