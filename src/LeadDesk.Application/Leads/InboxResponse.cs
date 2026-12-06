namespace LeadDesk.Application.Leads;

/// <summary>
/// One inbox page, newest first. Both counts cover every lead matching the query, not just this page;
/// <c>WithoutFollowUpCount</c> counts the matching leads with no activity yet.
/// </summary>
public sealed record InboxResponse(
    IReadOnlyList<InboxLead> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int WithoutFollowUpCount);
