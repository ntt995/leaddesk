using LeadDesk.Application.Leads;
using LeadDesk.Application.Users;
using LeadDesk.Infrastructure.Leads;
using LeadDesk.Infrastructure.Seeding;
using LeadDesk.Infrastructure.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LeadDesk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        DatabaseOptions databaseOptions)
    {
        services.AddSingleton(databaseOptions);
        services.AddDbContext<LeadDeskDbContext>(options =>
        {
            options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();

            if (databaseOptions.SeedDemoData)
            {
                // EF Core runs these after Migrate; they insert only into an empty table.
                options.UseSeeding((context, _) => DemoLeads.Seed(context, TimeProvider.System));
                options.UseAsyncSeeding((context, _, cancellationToken) =>
                    DemoLeads.SeedAsync(context, TimeProvider.System, cancellationToken));
            }
        });
        services.AddScoped<ILeadQueries, LeadQueries>();
        services.AddScoped<ILeadCommands, LeadCommands>();
        services.AddScoped<IUserDirectory, UserDirectory>();
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }

    /// <summary>Applies pending migrations (and demo seeding) when <see cref="DatabaseOptions.MigrateOnStartup"/> is on.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        if (!services.GetRequiredService<DatabaseOptions>().MigrateOnStartup)
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<LeadDeskDbContext>();
        await context.Database.MigrateAsync(cancellationToken);
    }
}
