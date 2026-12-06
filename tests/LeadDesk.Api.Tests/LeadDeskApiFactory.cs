using LeadDesk.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace LeadDesk.Api.Tests;

/// <summary>Runs the API against a throwaway PostgreSQL container. Needs Docker.</summary>
public sealed class LeadDeskApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18").Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:LeadDesk", _database.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:SeedDemoData", "false");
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
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE activities, leads");
        db.Leads.AddRange(leads);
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

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<LeadDeskApiFactory>
{
    public const string Name = "api";
}
