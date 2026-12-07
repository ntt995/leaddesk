using System.Net;

namespace LeadDesk.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class HealthTests(LeadDeskApiFactory factory)
{
    [Fact]
    public async Task Answers_healthy_without_a_token()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("not-a-token")]
    [InlineData("expired")]
    public async Task Ignores_a_bad_token_because_it_is_anonymous(string token)
    {
        using var client = factory.CreateClient();
        var value = token == "expired"
            ? LeadDeskApiFactory.CreateToken(TestUser.Maya, d =>
            {
                d.IssuedAt = DateTime.UtcNow.AddHours(-1);
                d.NotBefore = DateTime.UtcNow.AddHours(-1);
                d.Expires = DateTime.UtcNow.AddMinutes(-30);
            })
            : token;
        client.DefaultRequestHeaders.Authorization = LeadDeskApiFactory.Bearer(value);

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
