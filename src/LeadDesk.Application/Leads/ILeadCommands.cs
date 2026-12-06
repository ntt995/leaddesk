using LeadDesk.Application.Users;
using LeadDesk.Domain.Activities;

namespace LeadDesk.Application.Leads;

public interface ILeadCommands
{
    /// <summary>
    /// Appends an activity to a lead and moves its last activity forward, in one transaction.
    /// <paramref name="author"/> is the signed-in user. Returns the stored entry, or <c>null</c>
    /// when the lead does not exist.
    /// </summary>
    Task<ActivityLogEntry?> LogActivityAsync(
        Guid leadId, ActivityType type, string note, DateTimeOffset occurredAt, CurrentUser author,
        CancellationToken cancellationToken);
}
