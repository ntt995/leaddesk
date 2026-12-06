namespace LeadDesk.Domain.Activities;

public enum ActivityType
{
    Call,
    Email,
    Message,
    Meeting,
    Note,

    /// <summary>A lead's status changed. Only the server creates these; the log keeps them with the activities.</summary>
    StatusChange,
}

public static class ActivityTypeExtensions
{
    /// <summary>Whether this activity reaches the prospect, so it ends a lead's "New" state.</summary>
    public static bool CountsAsContact(this ActivityType type) =>
        type is ActivityType.Call or ActivityType.Email or ActivityType.Message or ActivityType.Meeting;
}
