using System.Security.Claims;
using LeadDesk.Api.Auth;

namespace LeadDesk.Api.Tests.Auth;

public sealed class PermissionsTests
{
    private static ClaimsPrincipal WithRoles(params string[] roles) =>
        new(new ClaimsIdentity(
            roles.Select(role => new Claim("roles", role)).Append(new Claim("sub", "kc-1")), "test"));

    [Theory]
    [InlineData("salesperson", new[] { "activities:log", "leads:change-status", "leads:read" })]
    [InlineData("sales-manager", new[] { "activities:log", "leads:change-status", "leads:read" })]
    [InlineData("clinic-owner", new[] { "leads:read" })]
    public void Maps_each_role(string role, string[] expected)
    {
        Assert.Equal(expected, Permissions.Of(WithRoles(role)));
    }

    [Fact]
    public void Several_roles_give_the_sorted_union_without_duplicates()
    {
        Assert.Equal(["activities:log", "leads:change-status", "leads:read"], Permissions.Of(WithRoles("clinic-owner", "salesperson", "sales-manager")));
    }

    [Fact]
    public void Unknown_and_identity_provider_default_roles_grant_nothing()
    {
        Assert.Empty(Permissions.Of(WithRoles("unknown-role", "default-roles-leaddesk", "offline_access", "uma_authorization", "Salesperson")));
    }

    [Fact]
    public void No_roles_claim_grants_nothing()
    {
        Assert.Empty(Permissions.Of(WithRoles()));
    }

    private static ClaimsPrincipal WithScope(string scope, params string[] roles) =>
        new(new ClaimsIdentity(
            roles.Select(role => new Claim("roles", role))
                .Append(new Claim("scope", scope))
                .Append(new Claim("sub", "kc-1")),
            "test"));

    [Theory]
    [InlineData("leads:ingest")]
    [InlineData("profile leads:ingest email")]
    public void The_ingest_scope_grants_only_the_ingest_permission(string scope)
    {
        Assert.Equal(["leads:ingest"], Permissions.Of(WithScope(scope)));
    }

    [Theory]
    [InlineData("leads:ingestx")]
    [InlineData("Leads:Ingest")]
    [InlineData("profile email")]
    [InlineData("")]
    public void Any_other_scope_grants_nothing(string scope)
    {
        Assert.Empty(Permissions.Of(WithScope(scope)));
    }

    [Fact]
    public void Roles_and_the_ingest_scope_give_the_sorted_union()
    {
        Assert.Equal(
            ["activities:log", "leads:change-status", "leads:ingest", "leads:read"],
            Permissions.Of(WithScope("leads:ingest", "salesperson")));
    }
}
