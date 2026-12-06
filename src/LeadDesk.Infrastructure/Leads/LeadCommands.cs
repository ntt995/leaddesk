using LeadDesk.Application.Leads;
using LeadDesk.Application.Users;
using LeadDesk.Domain.Activities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LeadDesk.Infrastructure.Leads;

internal sealed class LeadCommands(LeadDeskDbContext db, TimeProvider clock, ILogger<LeadCommands> logger) : ILeadCommands
{
    public async Task<ActivityLogEntry?> LogActivityAsync(
        Guid leadId, ActivityType type, string note, DateTimeOffset occurredAt, CurrentUser author,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        if (!await db.Leads.AnyAsync(lead => lead.Id == leadId, cancellationToken))
        {
            return null;
        }

        var now = clock.GetUtcNow();
        var activity = Activity.Record(leadId, type, note, occurredAt, author.Id, now);
        db.Activities.Add(activity);
        await db.SaveChangesAsync(cancellationToken);

        // One atomic row update: concurrent logs never lose the latest time and never conflict.
        await db.Leads
            .Where(lead => lead.Id == leadId
                && (lead.LastActivityAt == null || lead.LastActivityAt < activity.OccurredAt))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(lead => lead.LastActivityAt, activity.OccurredAt)
                    .SetProperty(lead => lead.UpdatedAt, now),
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Activity {ActivityId} logged for lead {LeadId}", activity.Id, leadId);

        return new ActivityLogEntry(activity.Id, activity.Type, activity.Note, activity.OccurredAt, author.DisplayName);
    }
}
