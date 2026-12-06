namespace LeadDesk.Application.Leads;

/// <summary>A lead's activity log, newest occurrence first.</summary>
public sealed record ActivityLogResponse(IReadOnlyList<ActivityLogEntry> Items);
