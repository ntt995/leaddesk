using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;
using LeadDesk.Domain.Users;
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

        // The author. EF indexes the foreign key.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(activity => activity.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(activity => activity.Type).HasConversion<string>().IsRequired();
        builder.Property(activity => activity.Note).IsRequired();
        builder.Property(activity => activity.FromStatus).HasConversion<string>();
        builder.Property(activity => activity.ToStatus).HasConversion<string>();

        builder.HasIndex(activity => new { activity.LeadId, activity.OccurredAt });
    }
}
