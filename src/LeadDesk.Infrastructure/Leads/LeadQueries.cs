using System.Text.RegularExpressions;
using LeadDesk.Application.Leads;
using LeadDesk.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace LeadDesk.Infrastructure.Leads;

internal sealed partial class LeadQueries(LeadDeskDbContext db) : ILeadQueries
{
    public async Task<InboxResponse> ListInboxAsync(InboxQuery query, CancellationToken cancellationToken)
    {
        var leads = Filter(db.Leads.AsNoTracking(), query);

        var totalCount = await leads.CountAsync(cancellationToken);
        var withoutFollowUpCount = await leads.CountAsync(lead => lead.LastActivityAt == null, cancellationToken);
        var items = await leads
            .OrderByDescending(lead => lead.ReceivedAt)
            .ThenByDescending(lead => lead.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(lead => new InboxLead(
                lead.Id,
                lead.FullName,
                lead.Phone,
                lead.Email,
                lead.ServiceInterest,
                lead.Status,
                lead.ReceivedAt,
                lead.LastActivityAt))
            .ToListAsync(cancellationToken);

        return new InboxResponse(items, query.Page, query.PageSize, totalCount, withoutFollowUpCount);
    }

    // Everything here translates to SQL with the search as a parameter; nothing is filtered in memory.
    private static IQueryable<Lead> Filter(IQueryable<Lead> leads, InboxQuery query)
    {
        if (query.Status is { } status)
        {
            leads = leads.Where(lead => lead.Status == status);
        }

        var search = query.Search?.Trim();
        if (string.IsNullOrEmpty(search))
        {
            return leads;
        }

        // \ is the ILIKE escape character, so %, _ and \ in the search match only themselves.
        var namePattern = "%" + LikeSpecialCharacters().Replace(search, @"\$0") + "%";
        if (PhoneLike().IsMatch(search) && NonDigits().Replace(search, "") is { Length: > 0 } digits)
        {
            return leads.Where(lead =>
                EF.Functions.ILike(lead.FullName, namePattern, @"\")
                || Regex.Replace(lead.Phone, "[^0-9]", "").Contains(digits));
        }

        return leads.Where(lead => EF.Functions.ILike(lead.FullName, namePattern, @"\"));
    }

    [GeneratedRegex(@"[\\%_]")]
    private static partial Regex LikeSpecialCharacters();

    [GeneratedRegex(@"^[0-9+\-().\s]+$")]
    private static partial Regex PhoneLike();

    [GeneratedRegex("[^0-9]")]
    private static partial Regex NonDigits();

    public Task<LeadDetails?> GetDetailsAsync(Guid id, CancellationToken cancellationToken) =>
        db.Leads
            .AsNoTracking()
            .Where(lead => lead.Id == id)
            .Select(lead => new LeadDetails(
                lead.Id,
                lead.ExternalRef,
                lead.Source,
                lead.FullName,
                lead.Phone,
                lead.Email,
                lead.ServiceInterest,
                lead.Message,
                lead.Status,
                lead.ReceivedAt,
                lead.LastActivityAt,
                lead.Version))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<ActivityLogResponse?> ListActivitiesAsync(Guid leadId, CancellationToken cancellationToken)
    {
        if (!await db.Leads.AnyAsync(lead => lead.Id == leadId, cancellationToken))
        {
            return null;
        }

        var items = await db.Activities
            .AsNoTracking()
            .Where(activity => activity.LeadId == leadId)
            .Join(db.Users, activity => activity.CreatedByUserId, user => user.Id,
                (activity, user) => new { activity, user.DisplayName })
            .OrderByDescending(row => row.activity.OccurredAt)
            .ThenByDescending(row => row.activity.Id)
            .Select(row => new ActivityLogEntry(
                row.activity.Id,
                row.activity.Type,
                row.activity.Note,
                row.activity.OccurredAt,
                row.DisplayName,
                row.activity.FromStatus,
                row.activity.ToStatus))
            .ToListAsync(cancellationToken);

        return new ActivityLogResponse(items);
    }
}
