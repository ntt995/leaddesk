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
}
