namespace LeadDesk.Domain.Activities;

/// <summary>A follow-up logged against a lead. Insert-only: there is no update or delete path.</summary>
public class Activity
{
    public const int NoteMaxLength = 2000;

    public Guid Id { get; private set; }
    public Guid LeadId { get; private set; }
    public ActivityType Type { get; private set; }
    public string Note { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The signed-in user who logged it; always from the access token, never from the request body.</summary>
    public Guid CreatedByUserId { get; private set; }

    private Activity()
    {
    }

    public static Activity Record(
        Guid leadId, ActivityType type, string note, DateTimeOffset occurredAt, Guid createdByUserId, DateTimeOffset now)
    {
        if (createdByUserId == Guid.Empty)
        {
            throw new ArgumentException("An activity needs the user who logged it.", nameof(createdByUserId));
        }

        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown activity type.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(note);
        var trimmed = note.Trim();
        if (trimmed.Length > NoteMaxLength)
        {
            throw new ArgumentException($"A note has at most {NoteMaxLength} characters.", nameof(note));
        }

        return new Activity
        {
            Id = Guid.CreateVersion7(),
            LeadId = leadId,
            Type = type,
            Note = trimmed,
            // Npgsql writes only offset-0 values to timestamptz.
            OccurredAt = occurredAt.ToUniversalTime(),
            CreatedAt = now,
            CreatedByUserId = createdByUserId,
        };
    }
}
