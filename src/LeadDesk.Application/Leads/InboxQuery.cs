using LeadDesk.Domain.Leads;

namespace LeadDesk.Application.Leads;

/// <summary>
/// One inbox page. <c>Search</c> matches part of the name, or the phone's digits when it looks like a phone
/// number; a blank search matches every lead. <c>Page</c> is 1-based.
/// </summary>
public sealed record InboxQuery(LeadStatus? Status, string? Search, int Page, int PageSize);
