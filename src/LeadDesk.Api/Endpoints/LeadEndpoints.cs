using LeadDesk.Application.Leads;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LeadDesk.Api.Endpoints;

public static class LeadEndpoints
{
    public static IEndpointRouteBuilder MapLeadEndpoints(this IEndpointRouteBuilder app)
    {
        var leads = app.MapGroup("/api/leads").WithTags("Leads");

        leads.MapGet("/", ListInboxAsync).WithName("ListLeads");

        return app;
    }

    private static async Task<Ok<InboxResponse>> ListInboxAsync(ILeadQueries queries, CancellationToken cancellationToken) =>
        TypedResults.Ok(await queries.ListInboxAsync(cancellationToken));
}
