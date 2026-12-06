using LeadDesk.Domain.Users;

namespace LeadDesk.Domain.Tests.Users;

public class UserTests
{
    [Fact]
    public void Register_keeps_the_values_and_gives_a_v7_id()
    {
        var user = User.Register("kc-123", "Maya Chen", "maya.chen@example.com");

        Assert.Equal("kc-123", user.Subject);
        Assert.Equal("Maya Chen", user.DisplayName);
        Assert.Equal("maya.chen@example.com", user.Email);
        Assert.Equal(7, user.Id.Version);
    }

    [Fact]
    public void Register_allows_a_missing_email()
    {
        Assert.Null(User.Register("kc-123", "Maya Chen", null).Email);
    }

    [Theory]
    [InlineData("", "Maya Chen")]
    [InlineData("  ", "Maya Chen")]
    [InlineData("kc-123", "")]
    [InlineData("kc-123", " ")]
    public void Register_rejects_a_blank_subject_or_display_name(string subject, string displayName)
    {
        Assert.ThrowsAny<ArgumentException>(() => User.Register(subject, displayName, null));
    }
}
