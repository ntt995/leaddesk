namespace LeadDesk.Domain.Activities;

/// <summary>A follow-up logged against a lead. Insert-only: there is no update or delete path.</summary>
public class Activity
{
    public Guid Id { get; private set; }
    public Guid LeadId { get; private set; }
    public ActivityType Type { get; private set; }
    public string Note { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private Activity()
    {
    }

    public static Activity Record(Guid leadId, ActivityType type, string note, DateTimeOffset occurredAt, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            LeadId = leadId,
            Type = type,
            Note = note,
            OccurredAt = occurredAt,
            CreatedAt = now,
        };
}
