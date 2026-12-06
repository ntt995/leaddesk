using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;
using LeadDesk.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace LeadDesk.Infrastructure;

public class LeadDeskDbContext(DbContextOptions<LeadDeskDbContext> options) : DbContext(options)
{
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LeadDeskDbContext).Assembly);
}
