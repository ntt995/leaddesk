using LeadDesk.Domain.Activities;
using LeadDesk.Domain.Leads;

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

    [Fact]
    public void Record_rejects_a_status_change()
    {
        Assert.Throws<ArgumentException>(() => Record(type: ActivityType.StatusChange));
    }

    [Theory]
    [InlineData(ActivityType.Call, true)]
    [InlineData(ActivityType.Email, true)]
    [InlineData(ActivityType.Message, true)]
    [InlineData(ActivityType.Meeting, true)]
    [InlineData(ActivityType.Note, false)]
    [InlineData(ActivityType.StatusChange, false)]
    public void CountsAsContact_is_true_only_for_activities_that_reach_the_prospect(ActivityType type, bool expected)
    {
        Assert.Equal(expected, type.CountsAsContact());
    }

    [Fact]
    public void RecordStatusChange_stores_from_to_the_trimmed_note_and_utc_occurred_at()
    {
        var local = new DateTimeOffset(2026, 12, 5, 16, 20, 0, TimeSpan.FromHours(7));

        var entry = Activity.RecordStatusChange(
            LeadId, LeadStatus.New, LeadStatus.Contacted, "  after first contact ", local, AuthorId, Now);

        Assert.Equal(ActivityType.StatusChange, entry.Type);
        Assert.Equal(LeadId, entry.LeadId);
        Assert.Equal(LeadStatus.New, entry.FromStatus);
        Assert.Equal(LeadStatus.Contacted, entry.ToStatus);
        Assert.Equal("after first contact", entry.Note);
        Assert.Equal(TimeSpan.Zero, entry.OccurredAt.Offset);
        Assert.Equal(local.UtcDateTime, entry.OccurredAt.UtcDateTime);
        Assert.Equal(Now, entry.CreatedAt);
        Assert.Equal(AuthorId, entry.CreatedByUserId);
        Assert.Equal(7, entry.Id.Version);
    }

    [Fact]
    public void RecordStatusChange_stores_an_empty_note_when_none_is_given()
    {
        var entry = Activity.RecordStatusChange(
            LeadId, LeadStatus.Contacted, LeadStatus.Qualified, null, Now, AuthorId, Now);

        Assert.Equal("", entry.Note);
    }

    [Fact]
    public void RecordStatusChange_rejects_the_same_status_twice()
    {
        Assert.Throws<ArgumentException>(() =>
            Activity.RecordStatusChange(LeadId, LeadStatus.Booked, LeadStatus.Booked, null, Now, AuthorId, Now));
    }

    [Fact]
    public void RecordStatusChange_rejects_a_missing_author()
    {
        Assert.Throws<ArgumentException>(() =>
            Activity.RecordStatusChange(LeadId, LeadStatus.New, LeadStatus.Contacted, null, Now, Guid.Empty, Now));
    }

    [Fact]
    public void Ordinary_activities_have_no_statuses()
    {
        var activity = Record();

        Assert.Null(activity.FromStatus);
        Assert.Null(activity.ToStatus);
    }
}
