namespace LeadDesk.Domain.Leads;

/// <summary>An enquiry from a prospective patient that has not become a booking yet.</summary>
public class Lead
{
    public Guid Id { get; private set; }
    public string ExternalRef { get; private set; } = null!;
    public string Source { get; private set; } = null!;
    public string FullName { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public string ServiceInterest { get; private set; } = null!;
    public string? Message { get; private set; }
    public LeadStatus Status { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public DateTimeOffset? LastActivityAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Changes on every write to the lead; guards manual status changes against stale edits.</summary>
    public uint Version { get; private set; }

    private Lead()
    {
    }

    public static Lead Receive(
        string externalRef,
        string source,
        string fullName,
        string phone,
        string email,
        string serviceInterest,
        string? message,
        DateTimeOffset receivedAt,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(phone);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceInterest);

        return new Lead
        {
            Id = Guid.CreateVersion7(),
            ExternalRef = externalRef,
            Source = source,
            FullName = fullName,
            Phone = phone,
            Email = email,
            ServiceInterest = serviceInterest,
            Message = message,
            Status = LeadStatus.New,
            ReceivedAt = receivedAt,
            LastActivityAt = null,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>
    /// Moves the lead to <paramref name="to"/> and returns the previous status. A lead never goes back to New.
    /// Setting the current status again is the caller's to handle.
    /// </summary>
    public LeadStatus ChangeStatus(LeadStatus to, DateTimeOffset now)
    {
        if (!Enum.IsDefined(to))
        {
            throw new ArgumentOutOfRangeException(nameof(to), to, "Unknown lead status.");
        }

        if (to == LeadStatus.New)
        {
            throw new ArgumentException("A lead can't go back to New.", nameof(to));
        }

        var previous = Status;
        Status = to;
        UpdatedAt = now;
        return previous;
    }
}
