using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using LeadDesk.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Testcontainers.PostgreSql;

namespace LeadDesk.Api.Tests;

/// <summary>Runs the API against a throwaway PostgreSQL container. Needs Docker.</summary>
public sealed class LeadDeskApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Issuer = "test-issuer";
    public const string Audience = "leaddesk-api";

    /// <summary>Signs test tokens. Only the signing key, issuer and configuration differ from production.</summary>
    public static readonly SymmetricSecurityKey SigningKey =
        new(Encoding.UTF8.GetBytes("leaddesk-tests-signing-key-0123456789-abcdef"));

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18").Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:LeadDesk", _database.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:SeedDemoData", "false");
        builder.ConfigureTestServices(services =>
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                // No Keycloak in tests: validate against the test key instead of fetching discovery metadata.
                options.Authority = null;
                options.ConfigurationManager = null;
                options.Configuration = null;
                options.TokenValidationParameters.ValidIssuer = Issuer;
                options.TokenValidationParameters.ValidAudience = Audience;
                options.TokenValidationParameters.IssuerSigningKey = SigningKey;
            }));
    }

    /// <summary>A client whose requests carry a valid access token for <paramref name="user"/> (default: Maya Chen).</summary>
    public HttpClient CreateClientAs(TestUser? user = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = Bearer(CreateToken(user ?? TestUser.Maya));
        return client;
    }

    public static AuthenticationHeaderValue Bearer(string token) => new("Bearer", token);

    /// <summary>An access token shaped like Keycloak's. <paramref name="tweak"/> breaks it on purpose.</summary>
    public static string CreateToken(TestUser user, Action<SecurityTokenDescriptor>? tweak = null)
    {
        var claims = new Dictionary<string, object>();
        if (user.Subject is not null) claims["sub"] = user.Subject;
        if (user.Name is not null) claims["name"] = user.Name;
        if (user.PreferredUsername is not null) claims["preferred_username"] = user.PreferredUsername;
        if (user.Email is not null) claims["email"] = user.Email;
        if (user.Roles.Length > 0) claims["roles"] = user.Roles;
        if (user.Scope is not null) claims["scope"] = user.Scope;

        var now = DateTime.UtcNow;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Claims = claims,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(5),
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
        };
        tweak?.Invoke(descriptor);
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    public async Task InitializeAsync()
    {
        await _database.StartAsync();
        // Creating the client starts the host, which applies migrations.
        CreateClient().Dispose();
    }

    public async Task ResetAsync(params Domain.Leads.Lead[] leads)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LeadDeskDbContext>();
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE activities, users, leads");
        db.Leads.AddRange(leads);
        await db.SaveChangesAsync();
    }

    public async Task AddUsersAsync(params Domain.Users.User[] users)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LeadDeskDbContext>();
        db.Users.AddRange(users);
        await db.SaveChangesAsync();
    }

    public async Task AddActivitiesAsync(params Domain.Activities.Activity[] activities)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LeadDeskDbContext>();
        db.Activities.AddRange(activities);
        await db.SaveChangesAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}

/// <summary>The claims a test token carries; null leaves a claim out.</summary>
public sealed record TestUser(
    string? Subject,
    string? Name,
    string? Email,
    string? PreferredUsername = null,
    string[]? RoleList = null,
    string? Scope = null)
{
    public string[] Roles => RoleList ?? [];

    public static readonly TestUser Maya =
        new("kc-maya", "Maya Chen", "maya.chen@example.com", "maya.chen", ["salesperson"]);
    public static readonly TestUser Leo =
        new("kc-leo", "Leo Martins", "leo.martins@example.com", "leo.martins", ["sales-manager"]);
    public static readonly TestUser Olivia =
        new("kc-olivia", "Olivia Reed", "olivia.reed@example.com", "olivia.reed", ["clinic-owner"]);
    public static readonly TestUser NoRole =
        new("kc-norole", "Nadia Noble", "nadia.noble@example.com", "nadia.noble");

    /// <summary>The booking platform's service account, shaped like a Keycloak Client Credentials token.</summary>
    public static readonly TestUser BookingPlatform =
        new("kc-booking-platform", null, null, "service-account-leaddesk-booking-platform", Scope: "leads:ingest");
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<LeadDeskApiFactory>
{
    public const string Name = "api";
}
