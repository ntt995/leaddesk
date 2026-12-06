using System.Collections.Frozen;
using System.Security.Claims;

namespace LeadDesk.Api.Auth;

/// <summary>
/// The one place where identity-provider roles meet LeadDesk permissions. Endpoints ask for a
/// permission, never a role. Roles come only from the validated access token's <c>roles</c> claim.
/// </summary>
public static class Permissions
{
    public const string LeadsRead = "leads:read";
    public const string ActivitiesLog = "activities:log";
    public const string LeadsChangeStatus = "leads:change-status";

    public static readonly IReadOnlyList<string> All = [LeadsRead, ActivitiesLog, LeadsChangeStatus];

    /// <summary>The claim the identity provider puts realm roles in.</summary>
    public const string RoleClaimType = "roles";

    private static readonly FrozenDictionary<string, string[]> ByRole = new Dictionary<string, string[]>
    {
        ["salesperson"] = [LeadsRead, ActivitiesLog, LeadsChangeStatus],
        ["sales-manager"] = [LeadsRead, ActivitiesLog, LeadsChangeStatus],
        ["clinic-owner"] = [LeadsRead],
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Every permission the user's roles grant: distinct, sorted ordinally. Unknown roles grant nothing.</summary>
    public static IReadOnlyList<string> Of(ClaimsPrincipal user) =>
        user.FindAll(RoleClaimType)
            .SelectMany(role => ByRole.GetValueOrDefault(role.Value, []))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
}
