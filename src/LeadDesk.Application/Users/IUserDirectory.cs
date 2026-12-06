namespace LeadDesk.Application.Users;

/// <summary>Who the signed-in user is, as the identity provider's token says.</summary>
public sealed record UserIdentity(string Subject, string DisplayName, string? Email);

/// <summary>The signed-in user's LeadDesk record.</summary>
public sealed record CurrentUser(Guid Id, string DisplayName, string? Email);

public interface IUserDirectory
{
    /// <summary>
    /// Creates the user on first sign-in, or refreshes their name and email from the token.
    /// One atomic statement, so concurrent first requests never fail.
    /// </summary>
    Task<CurrentUser> EnsureAsync(UserIdentity identity, CancellationToken cancellationToken);
}
