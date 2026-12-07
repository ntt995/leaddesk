namespace LeadDesk.Simulator;

/// <summary>Where the simulated booking platform sends leads, and how it signs in. Section <c>Simulator</c>.</summary>
public sealed class SimulatorOptions
{
    public const string SectionName = "Simulator";

    /// <summary>The LeadDesk API, for example <c>http://localhost:5251</c>.</summary>
    public Uri? ApiBaseUrl { get; set; }

    /// <summary>The OIDC issuer; its discovery document names the token endpoint.</summary>
    public Uri? Authority { get; set; }

    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    /// <summary>Time between two sends. The first lead goes out on start.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Optional file touched after every tick, for a container health check. Unset writes nothing.</summary>
    public string? HeartbeatFile { get; set; }

    public bool IsValid() =>
        ApiBaseUrl is { IsAbsoluteUri: true }
        && Authority is { IsAbsoluteUri: true }
        && !string.IsNullOrWhiteSpace(ClientId)
        && !string.IsNullOrWhiteSpace(ClientSecret)
        && Interval > TimeSpan.Zero;
}
