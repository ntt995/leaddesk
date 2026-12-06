using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeadDesk.Infrastructure.Configurations;

internal sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        builder.HasKey(activity => activity.Id);
        builder.Property(activity => activity.Id).ValueGeneratedNever();

        builder.HasOne<Lead>()
            .WithMany()
            .HasForeignKey(activity => activity.LeadId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(activity => activity.Type).HasConversion<string>().IsRequired();
        builder.Property(activity => activity.Note).IsRequired();

        builder.HasIndex(activity => new { activity.LeadId, activity.OccurredAt });
    }
}
