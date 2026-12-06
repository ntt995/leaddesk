using LeadDesk.Domain.Activities;

namespace LeadDesk.Domain.Tests.Activities;

public class ActivityTests
{
    private static readonly Guid LeadId = Guid.CreateVersion7();
    private static readonly Guid AuthorId = Guid.CreateVersion7();
    private static readonly DateTimeOffset OccurredAt = new(2026, 12, 5, 9, 20, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static Activity Record(
        string note = "Left a voicemail.",
        ActivityType type = ActivityType.Call,
        DateTimeOffset? occurredAt = null) =>
        Activity.Record(LeadId, type, note, occurredAt ?? OccurredAt, AuthorId, Now);

    [Fact]
    public void Record_keeps_given_values_and_takes_created_at_from_now()
    {
        var activity = Record();

        Assert.Equal(LeadId, activity.LeadId);
        Assert.Equal(ActivityType.Call, activity.Type);
        Assert.Equal("Left a voicemail.", activity.Note);
        Assert.Equal(OccurredAt, activity.OccurredAt);
        Assert.Equal(Now, activity.CreatedAt);
        Assert.Equal(AuthorId, activity.CreatedByUserId);
        Assert.Equal(7, activity.Id.Version);
    }

    [Fact]
    public void Record_rejects_a_missing_author()
    {
        Assert.Throws<ArgumentException>(() =>
            Activity.Record(LeadId, ActivityType.Call, "Left a voicemail.", OccurredAt, Guid.Empty, Now));
    }

    [Fact]
    public void Record_trims_the_note()
    {
        Assert.Equal("Called back.", Record(note: "  Called back.\n ").Note);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\t")]
    public void Record_rejects_a_blank_note(string note)
    {
        Assert.ThrowsAny<ArgumentException>(() => Record(note: note));
    }

    [Fact]
    public void Record_accepts_a_note_of_exactly_the_maximum_length()
    {
        Assert.Equal(Activity.NoteMaxLength, Record(note: new string('a', Activity.NoteMaxLength)).Note.Length);
    }

    [Fact]
    public void Record_rejects_a_note_longer_than_the_maximum_length()
    {
        Assert.Throws<ArgumentException>(() => Record(note: new string('a', Activity.NoteMaxLength + 1)));
    }

    [Fact]
    public void Record_rejects_an_undefined_type()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Record(type: (ActivityType)99));
    }

    [Fact]
    public void Record_stores_occurred_at_as_the_same_instant_in_utc()
    {
        var local = new DateTimeOffset(2026, 12, 5, 16, 20, 0, TimeSpan.FromHours(7));

        var activity = Record(occurredAt: local);

        Assert.Equal(TimeSpan.Zero, activity.OccurredAt.Offset);
        Assert.Equal(local.UtcDateTime, activity.OccurredAt.UtcDateTime);
    }
}
