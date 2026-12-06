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
}
