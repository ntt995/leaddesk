using LeadDesk.Domain.Leads;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeadDesk.Infrastructure.Configurations;

internal sealed class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> builder)
    {
        builder.HasKey(lead => lead.Id);
        builder.Property(lead => lead.Id).ValueGeneratedNever();

        builder.Property(lead => lead.ExternalRef).IsRequired();
        builder.HasIndex(lead => lead.ExternalRef).IsUnique();

        builder.Property(lead => lead.Source).IsRequired();
        builder.Property(lead => lead.FullName).IsRequired();
        builder.Property(lead => lead.Phone).IsRequired();
        builder.Property(lead => lead.Email).IsRequired();
        builder.Property(lead => lead.ServiceInterest).IsRequired();

        builder.Property(lead => lead.Status).HasConversion<string>().IsRequired();

        // Npgsql maps a uint row version to PostgreSQL's xmin system column: no column of its own.
        builder.Property(lead => lead.Version).IsRowVersion();
    }
}
