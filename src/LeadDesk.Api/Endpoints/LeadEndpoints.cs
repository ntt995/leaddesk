using System.Security.Claims;
using LeadDesk.Api.Auth;
using LeadDesk.Application.Leads;
using LeadDesk.Application.Users;
using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LeadDesk.Api.Endpoints;

public static class LeadEndpoints
{
    public static IEndpointRouteBuilder MapLeadEndpoints(this IEndpointRouteBuilder app)
    {
        var leads = app.MapGroup("/api/leads").WithTags("Leads").RequireAuthorization();

        leads.MapPost("/", ReceiveLeadAsync).WithName("ReceiveLead")
            .RequireAuthorization(Permissions.LeadsIngest)
            .ProducesValidationProblem();
        leads.MapGet("/", ListInboxAsync).WithName("ListLeads")
            .RequireAuthorization(Permissions.LeadsRead)
            .ProducesValidationProblem();
        leads.MapGet("/{id:guid}", GetLeadAsync).WithName("GetLead")
            .RequireAuthorization(Permissions.LeadsRead);
        leads.MapGet("/{id:guid}/activities", ListActivitiesAsync).WithName("ListLeadActivities")
            .RequireAuthorization(Permissions.LeadsRead);
        leads.MapPost("/{id:guid}/activities", LogActivityAsync).WithName("LogLeadActivity")
            .RequireAuthorization(Permissions.ActivitiesLog)
            .ProducesValidationProblem();
        leads.MapPatch("/{id:guid}/status", ChangeLeadStatusAsync).WithName("ChangeLeadStatus")
            .RequireAuthorization(Permissions.LeadsChangeStatus)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    // AddValidation has already rejected a missing, blank or too long field and an invalid email, so the
    // null-forgiving reads below are safe. The body holds personal data: never log it.
    private static async Task<Results<Created<ReceivedLead>, Ok<ReceivedLead>>> ReceiveLeadAsync(
        ReceiveLeadRequest request, ILeadCommands commands, CancellationToken cancellationToken)
    {
        var result = await commands.ReceiveAsync(
            new NewLead(
                request.ExternalRef!.Trim(),
                request.Source!.Trim(),
                request.FullName!.Trim(),
                request.Phone!.Trim(),
                request.Email!.Trim(),
                request.ServiceInterest!.Trim(),
                string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim()),
            cancellationToken);

        var body = new ReceivedLead(result.Id, result.ExternalRef);
        return result.Created
            ? TypedResults.Created($"/api/leads/{result.Id}", body)
            : TypedResults.Ok(body);
    }

    // AddValidation has already rejected an unknown status, a q over 100 characters and an out-of-range page
    // or page size. q holds names and phone numbers: never log it.
    private static async Task<Ok<InboxResponse>> ListInboxAsync(
        [AsParameters] InboxQueryRequest request, ILeadQueries queries, CancellationToken cancellationToken) =>
        TypedResults.Ok(await queries.ListInboxAsync(
            new InboxQuery(
                string.IsNullOrEmpty(request.Status) ? null : Enum.Parse<LeadStatus>(request.Status),
                request.Q,
                request.Page ?? 1,
                request.PageSize ?? 10),
            cancellationToken));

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
    private static async Task<Results<Created<ActivityLogEntry>, ValidationProblem, NotFound>> LogActivityAsync(
        Guid id, LogActivityRequest request, ClaimsPrincipal user, IUserDirectory users, ILeadCommands commands,
        CancellationToken cancellationToken)
    {
        if (request.Type == ActivityType.StatusChange)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["type"] = ["Status changes are recorded by changing the lead's status."],
            });
        }

        var author = await users.EnsureAsync(user.ToUserIdentity(), cancellationToken);
        return await commands.LogActivityAsync(
                id, request.Type!.Value, request.Note!, request.OccurredAt!.Value, author, cancellationToken) is { } entry
            ? TypedResults.Created((string?)null, entry)
            : TypedResults.NotFound();
    }

    // AddValidation has already rejected a missing or unknown status and a missing version.
    // "Never back to New" is Lead.ChangeStatus's rule; this check only gives it a 400 shape.
    private static async Task<Results<Ok<LeadDetails>, ValidationProblem, NotFound, ProblemHttpResult>>
        ChangeLeadStatusAsync(
            Guid id, ChangeStatusRequest request, ClaimsPrincipal user, IUserDirectory users, ILeadCommands commands,
            ILeadQueries queries, CancellationToken cancellationToken)
    {
        if (request.Status == LeadStatus.New)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["status"] = ["A lead can't go back to New."],
            });
        }

        var author = await users.EnsureAsync(user.ToUserIdentity(), cancellationToken);
        var result = await commands.ChangeStatusAsync(
            id, request.Status!.Value, request.Version!.Value, author, cancellationToken);

        if (result == ChangeStatusResult.Conflict)
        {
            // Problem(...) rather than Conflict<ProblemDetails>, which would be sent as plain application/json.
            return TypedResults.Problem(
                title: "This lead changed since you loaded it.", statusCode: StatusCodes.Status409Conflict);
        }

        return result != ChangeStatusResult.NotFound
            && await queries.GetDetailsAsync(id, cancellationToken) is { } lead
            ? TypedResults.Ok(lead)
            : TypedResults.NotFound();
    }
}
