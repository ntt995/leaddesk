using System.Collections.Frozen;
using System.Security.Claims;

namespace LeadDesk.Api.Auth;

/// <summary>
/// The one place where the access token meets LeadDesk permissions. Endpoints ask for a permission, never a
/// role or scope. User permissions come only from the validated token's <c>roles</c> claim; the intake
/// permission comes only from the <c>leads:ingest</c> scope the booking platform's client is granted.
/// </summary>
public static class Permissions
{
    public const string LeadsRead = "leads:read";
    public const string ActivitiesLog = "activities:log";
    public const string LeadsChangeStatus = "leads:change-status";
    public const string LeadsIngest = "leads:ingest";

    public static readonly IReadOnlyList<string> All = [LeadsRead, ActivitiesLog, LeadsChangeStatus, LeadsIngest];

    /// <summary>The claim the identity provider puts realm roles in.</summary>
    public const string RoleClaimType = "roles";

    /// <summary>The OAuth scopes granted to the token, space-separated in one claim.</summary>
    public const string ScopeClaimType = "scope";

    /// <summary>The scope that grants <see cref="LeadsIngest"/>.</summary>
    public const string IngestScope = "leads:ingest";

    private static readonly FrozenDictionary<string, string[]> ByRole = new Dictionary<string, string[]>
    {
        ["salesperson"] = [LeadsRead, ActivitiesLog, LeadsChangeStatus],
        ["sales-manager"] = [LeadsRead, ActivitiesLog, LeadsChangeStatus],
        ["clinic-owner"] = [LeadsRead],
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    /// Every permission the token grants: distinct, sorted ordinally. Unknown roles and scopes grant nothing.
    /// </summary>
    public static IReadOnlyList<string> Of(ClaimsPrincipal user) =>
        user.FindAll(RoleClaimType)
            .SelectMany(role => ByRole.GetValueOrDefault(role.Value, []))
            .Concat(HasScope(user, IngestScope) ? [LeadsIngest] : [])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

    private static bool HasScope(ClaimsPrincipal user, string scope) =>
        user.FindAll(ScopeClaimType)
            .Any(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(scope, StringComparer.Ordinal));
}
