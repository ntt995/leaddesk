using System.Security.Claims;
using LeadDesk.Api.Auth;
using LeadDesk.Application.Leads;
using LeadDesk.Application.Users;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LeadDesk.Api.Endpoints;

public static class LeadEndpoints
{
    public static IEndpointRouteBuilder MapLeadEndpoints(this IEndpointRouteBuilder app)
    {
        var leads = app.MapGroup("/api/leads").WithTags("Leads").RequireAuthorization();

        leads.MapGet("/", ListInboxAsync).WithName("ListLeads")
            .RequireAuthorization(Permissions.LeadsRead);
        leads.MapGet("/{id:guid}", GetLeadAsync).WithName("GetLead")
            .RequireAuthorization(Permissions.LeadsRead);
        leads.MapGet("/{id:guid}/activities", ListActivitiesAsync).WithName("ListLeadActivities")
            .RequireAuthorization(Permissions.LeadsRead);
        leads.MapPost("/{id:guid}/activities", LogActivityAsync).WithName("LogLeadActivity")
            .RequireAuthorization(Permissions.ActivitiesLog)
            .ProducesValidationProblem();

        return app;
    }

    private static async Task<Ok<InboxResponse>> ListInboxAsync(ILeadQueries queries, CancellationToken cancellationToken) =>
        TypedResults.Ok(await queries.ListInboxAsync(cancellationToken));

    private static async Task<Results<Ok<LeadDetails>, NotFound>> GetLeadAsync(
        Guid id, ILeadQueries queries, CancellationToken cancellationToken) =>
        await queries.GetDetailsAsync(id, cancellationToken) is { } lead
            ? TypedResults.Ok(lead)
            : TypedResults.NotFound();

    private static async Task<Results<Ok<ActivityLogResponse>, NotFound>> ListActivitiesAsync(
        Guid id, ILeadQueries queries, CancellationToken cancellationToken) =>
        await queries.ListActivitiesAsync(id, cancellationToken) is { } log
            ? TypedResults.Ok(log)
            : TypedResults.NotFound();

    // AddValidation rejects an invalid body with 400 problem details before this runs,
    // so the null-forgiving reads below are safe. The author is the token's user, never the body.
    private static async Task<Results<Created<ActivityLogEntry>, NotFound>> LogActivityAsync(
        Guid id, LogActivityRequest request, ClaimsPrincipal user, IUserDirectory users, ILeadCommands commands,
        CancellationToken cancellationToken)
    {
        var author = await users.EnsureAsync(user.ToUserIdentity(), cancellationToken);
        return await commands.LogActivityAsync(
                id, request.Type!.Value, request.Note!, request.OccurredAt!.Value, author, cancellationToken) is { } entry
            ? TypedResults.Created((string?)null, entry)
            : TypedResults.NotFound();
    }
}
