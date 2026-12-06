using LeadDesk.Application.Leads;
using Microsoft.EntityFrameworkCore;

namespace LeadDesk.Infrastructure.Leads;

internal sealed class LeadQueries(LeadDeskDbContext db) : ILeadQueries
{
    public async Task<InboxResponse> ListInboxAsync(CancellationToken cancellationToken)
    {
        var items = await db.Leads
            .AsNoTracking()
            .OrderByDescending(lead => lead.ReceivedAt)
            .ThenByDescending(lead => lead.Id)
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

        return new InboxResponse(items);
    }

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
                lead.LastActivityAt))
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
            .OrderByDescending(activity => activity.OccurredAt)
            .ThenByDescending(activity => activity.Id)
            .Select(activity => new ActivityLogEntry(
                activity.Id,
                activity.Type,
                activity.Note,
                activity.OccurredAt))
            .ToListAsync(cancellationToken);

        return new ActivityLogResponse(items);
    }
}
