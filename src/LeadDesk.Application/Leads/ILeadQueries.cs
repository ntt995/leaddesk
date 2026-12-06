namespace LeadDesk.Application.Leads;

public interface ILeadQueries
{
    /// <summary>One page of the leads matching <paramref name="query"/>, newest received first.</summary>
    Task<InboxResponse> ListInboxAsync(InboxQuery query, CancellationToken cancellationToken);

    /// <summary>One lead's details, or <c>null</c> when it does not exist.</summary>
    Task<LeadDetails?> GetDetailsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>A lead's activities, newest occurrence first, or <c>null</c> when the lead does not exist.</summary>
    Task<ActivityLogResponse?> ListActivitiesAsync(Guid leadId, CancellationToken cancellationToken);
}
