namespace LeadDesk.Application.Leads;

/// <summary>The inbox, newest first. An envelope so paging fields can be added without breaking clients.</summary>
public sealed record InboxResponse(IReadOnlyList<InboxLead> Items);
