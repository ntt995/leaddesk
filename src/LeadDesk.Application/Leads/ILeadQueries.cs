namespace LeadDesk.Application.Leads;

public interface ILeadQueries
{
    /// <summary>All leads, newest received first.</summary>
    Task<InboxResponse> ListInboxAsync(CancellationToken cancellationToken);
}
