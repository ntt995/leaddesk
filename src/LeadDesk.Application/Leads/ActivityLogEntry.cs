using LeadDesk.Domain.Activities;

namespace LeadDesk.Application.Leads;

/// <summary>One entry in a lead's activity log.</summary>
public sealed record ActivityLogEntry(
    Guid Id,
    ActivityType Type,
    string Note,
    DateTimeOffset OccurredAt,
    string AuthorName);
