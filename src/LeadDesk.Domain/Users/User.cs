namespace LeadDesk.Domain.Users;

/// <summary>Someone who signed in through the identity provider. No passwords or roles live here.</summary>
public class User
{
    public Guid Id { get; private set; }

    /// <summary>The OIDC <c>sub</c> claim: stable and unique per identity-provider user.</summary>
    public string Subject { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public string? Email { get; private set; }

    private User()
    {
    }

    public static User Register(string subject, string displayName, string? email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        return new User
        {
            Id = Guid.CreateVersion7(),
            Subject = subject,
            DisplayName = displayName,
            Email = email,
        };
    }
}
