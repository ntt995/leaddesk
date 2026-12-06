using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace LeadDesk.Simulator;

/// <summary>
/// Gets and caches a Client Credentials access token. The token endpoint comes from the authority's standard
/// OIDC discovery document, so no identity-provider-specific URL is needed.
/// </summary>
public sealed class TokenClient(HttpClient http, IOptions<SimulatorOptions> options, TimeProvider clock)
{
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(30);

    private Uri? _tokenEndpoint;
    private string? _accessToken;
    private DateTimeOffset _refreshAt;

    public async Task<string> GetAsync(CancellationToken cancellationToken)
    {
        if (_accessToken is not null && clock.GetUtcNow() < _refreshAt)
        {
            return _accessToken;
        }

        var settings = options.Value;
        _tokenEndpoint ??= await DiscoverTokenEndpointAsync(settings, cancellationToken);

        using var request = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = settings.ClientId ?? "",
            ["client_secret"] = settings.ClientSecret ?? "",
            ["scope"] = "leads:ingest",
        });
        using var response = await http.PostAsync(_tokenEndpoint, request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken)
            ?? throw new InvalidOperationException("The token endpoint returned an empty body.");
        if (string.IsNullOrEmpty(token.AccessToken))
        {
            throw new InvalidOperationException("The token endpoint returned no access token.");
        }

        _accessToken = token.AccessToken;
        _refreshAt = clock.GetUtcNow() + TimeSpan.FromSeconds(token.ExpiresIn) - RefreshMargin;
        return _accessToken;
    }

    /// <summary>Forgets the cached token, so the next call gets a fresh one.</summary>
    public void Invalidate() => _accessToken = null;

    private async Task<Uri> DiscoverTokenEndpointAsync(SimulatorOptions settings, CancellationToken cancellationToken)
    {
        var authority = settings.Authority?.ToString().TrimEnd('/')
            ?? throw new InvalidOperationException("Simulator:Authority is not configured.");
        var discovery = await http.GetFromJsonAsync<DiscoveryDocument>(
            $"{authority}/.well-known/openid-configuration", cancellationToken);
        return discovery?.TokenEndpoint is { } endpoint
            ? new Uri(endpoint)
            : throw new InvalidOperationException("The discovery document has no token_endpoint.");
    }

    private sealed record DiscoveryDocument([property: JsonPropertyName("token_endpoint")] string? TokenEndpoint);

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
