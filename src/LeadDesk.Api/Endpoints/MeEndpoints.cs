using System.Security.Claims;
using LeadDesk.Application.Users;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LeadDesk.Api.Endpoints;

public static class MeEndpoints
{
    public static IEndpointRouteBuilder MapMeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/me", GetCurrentUserAsync)
            .WithName("GetCurrentUser")
            .WithTags("Me")
            .RequireAuthorization();
        return app;
    }

    /// <summary>The signed-in user; the first call creates their LeadDesk record.</summary>
    private static async Task<Ok<CurrentUser>> GetCurrentUserAsync(
        ClaimsPrincipal user, IUserDirectory users, CancellationToken cancellationToken) =>
        TypedResults.Ok(await users.EnsureAsync(user.ToUserIdentity(), cancellationToken));
}
