using System.Security.Claims;
using LeadDesk.Api.Auth;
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

    /// <summary>The signed-in user and what they may do; the first call creates their LeadDesk record.</summary>
    private static async Task<Ok<MeResponse>> GetCurrentUserAsync(
        ClaimsPrincipal user, IUserDirectory users, CancellationToken cancellationToken)
    {
        var current = await users.EnsureAsync(user.ToUserIdentity(), cancellationToken);
        return TypedResults.Ok(new MeResponse(current.Id, current.DisplayName, current.Email, Permissions.Of(user)));
    }
}

/// <summary>Body of <c>GET /api/me</c>.</summary>
public sealed record MeResponse(Guid Id, string DisplayName, string? Email, IReadOnlyList<string> Permissions);
