using System.Security.Claims;
using LeadDesk.Application.Users;

namespace LeadDesk.Api.Endpoints;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// The signed-in user as the token describes them. Claim names are the raw OIDC ones
    /// (MapInboundClaims is off). Token validation already rejects a token without <c>sub</c>.
    /// </summary>
    public static UserIdentity ToUserIdentity(this ClaimsPrincipal principal)
    {
        var subject = principal.FindFirstValue("sub")
            ?? throw new InvalidOperationException("An authenticated principal has no 'sub' claim.");
        var displayName = NonBlank(principal.FindFirstValue("name"))
            ?? NonBlank(principal.FindFirstValue("preferred_username"))
            ?? subject;
        return new UserIdentity(subject, displayName, NonBlank(principal.FindFirstValue("email")));
    }

    private static string? NonBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
