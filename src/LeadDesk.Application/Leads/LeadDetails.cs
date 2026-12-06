using LeadDesk.Domain.Leads;

namespace LeadDesk.Application.Leads;

/// <summary>Everything about one lead, for the details view. <c>Version</c> changes on every write to the lead.</summary>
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
    DateTimeOffset? LastActivityAt,
    uint Version);
