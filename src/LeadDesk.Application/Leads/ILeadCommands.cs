using LeadDesk.Application.Users;
using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;

namespace LeadDesk.Application.Leads;

public interface ILeadCommands
{
    /// <summary>
    /// Stores a lead from the booking platform as New, received now, unless one with the same
    /// <see cref="NewLead.ExternalRef"/> (exact, case-sensitive) already exists. Idempotent: a repeat, or a
    /// concurrent duplicate, returns the stored lead with <c>Created = false</c> and never changes it.
    /// </summary>
    Task<ReceiveLeadResult> ReceiveAsync(NewLead lead, CancellationToken cancellationToken);

    /// <summary>
    /// Appends an activity to a lead and moves its last activity forward, in one transaction. The first
    /// contact on a New lead also moves it to Contacted and records that in the log.
    /// <paramref name="author"/> is the signed-in user. Returns the stored entry, or <c>null</c>
    /// when the lead does not exist.
    /// </summary>
    Task<ActivityLogEntry?> LogActivityAsync(
        Guid leadId, ActivityType type, string note, DateTimeOffset occurredAt, CurrentUser author,
        CancellationToken cancellationToken);

    /// <summary>
    /// Moves a lead to <paramref name="to"/> and records the change in its log, in one transaction, if the
    /// lead is still at <paramref name="version"/>. <paramref name="author"/> is the signed-in user.
    /// </summary>
    Task<ChangeStatusResult> ChangeStatusAsync(
        Guid leadId, LeadStatus to, uint version, CurrentUser author, CancellationToken cancellationToken);
}
