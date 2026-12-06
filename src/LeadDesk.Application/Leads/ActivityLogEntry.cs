using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;

namespace LeadDesk.Application.Leads;

/// <summary>One entry in a lead's activity log. The statuses are set only for <see cref="ActivityType.StatusChange"/>.</summary>
public sealed record ActivityLogEntry(
    Guid Id,
    ActivityType Type,
    string Note,
    DateTimeOffset OccurredAt,
    string AuthorName,
    LeadStatus? FromStatus,
    LeadStatus? ToStatus);
