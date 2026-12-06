using LeadDesk.Application.Leads;
using LeadDesk.Application.Users;
using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LeadDesk.Infrastructure.Leads;

internal sealed class LeadCommands(LeadDeskDbContext db, TimeProvider clock, ILogger<LeadCommands> logger) : ILeadCommands
{
    private const string ExternalRefIndex = "ix_leads_external_ref";

    public async Task<ReceiveLeadResult> ReceiveAsync(NewLead lead, CancellationToken cancellationToken)
    {
        if (await FindByExternalRefAsync(lead.ExternalRef, cancellationToken) is { } existing)
        {
            return Existing(existing);
        }

        var now = clock.GetUtcNow();
        var received = Lead.Receive(
            lead.ExternalRef, lead.Source, lead.FullName, lead.Phone, lead.Email, lead.ServiceInterest, lead.Message,
            receivedAt: now, now: now);
        db.Leads.Add(received);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: ExternalRefIndex,
        })
        {
            // A concurrent request stored this external ref first; the unique index kept it to one row.
            db.ChangeTracker.Clear();
            var winner = await FindByExternalRefAsync(lead.ExternalRef, cancellationToken)
                ?? throw new InvalidOperationException("The lead that won the external ref race is missing.", exception);
            return Existing(winner);
        }

        logger.LogInformation("Lead {LeadId} received", received.Id);
        return new ReceiveLeadResult(received.Id, received.ExternalRef, Created: true);
    }

    private Task<Lead?> FindByExternalRefAsync(string externalRef, CancellationToken cancellationToken) =>
        db.Leads.AsNoTracking().SingleOrDefaultAsync(stored => stored.ExternalRef == externalRef, cancellationToken);

    private ReceiveLeadResult Existing(Lead lead)
    {
        logger.LogInformation("Lead {LeadId} already received", lead.Id);
        return new ReceiveLeadResult(lead.Id, lead.ExternalRef, Created: false);
    }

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

        if (type.CountsAsContact())
        {
            // The conditional update is the guard: of concurrent first contacts, exactly one moves the lead.
            var moved = await db.Leads
                .Where(lead => lead.Id == leadId && lead.Status == LeadStatus.New)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(lead => lead.Status, LeadStatus.Contacted)
                        .SetProperty(lead => lead.UpdatedAt, now),
                    cancellationToken);

            if (moved == 1)
            {
                db.Activities.Add(SortedAbove(activity, () => Activity.RecordStatusChange(
                    leadId, LeadStatus.New, LeadStatus.Contacted, "after first contact", activity.OccurredAt,
                    author.Id, now)));
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Activity {ActivityId} logged for lead {LeadId}", activity.Id, leadId);

        return new ActivityLogEntry(
            activity.Id, activity.Type, activity.Note, activity.OccurredAt, author.DisplayName, null, null);
    }

    public async Task<ChangeStatusResult> ChangeStatusAsync(
        Guid leadId, LeadStatus to, uint version, CurrentUser author, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var lead = await db.Leads.SingleOrDefaultAsync(lead => lead.Id == leadId, cancellationToken);
        if (lead is null)
        {
            return ChangeStatusResult.NotFound;
        }

        // Optimistic concurrency on xmin: the save only matches the row the caller loaded.
        db.Entry(lead).Property(lead => lead.Version).OriginalValue = version;
        if (lead.Version != version)
        {
            return ChangeStatusResult.Conflict;
        }

        if (lead.Status == to)
        {
            return ChangeStatusResult.Unchanged;
        }

        var now = clock.GetUtcNow();
        var from = lead.ChangeStatus(to, now);
        db.Activities.Add(Activity.RecordStatusChange(leadId, from, to, null, now, author.Id, now));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ChangeStatusResult.Conflict;
        }

        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Lead {LeadId} status changed", leadId);

        return ChangeStatusResult.Changed;
    }

    /// <summary>
    /// The log sorts same-time entries by id, newest first, and Guid.CreateVersion7 is random within one
    /// millisecond. A status entry must sort above the activity that caused it, so draw again until it does.
    /// </summary>
    private static Activity SortedAbove(Activity cause, Func<Activity> record)
    {
        Activity entry;
        do
        {
            entry = record();
        }
        while (entry.Id.CompareTo(cause.Id) <= 0);

        return entry;
    }
}
