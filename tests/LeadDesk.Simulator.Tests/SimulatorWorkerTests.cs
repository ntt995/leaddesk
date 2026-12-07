using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LeadDesk.Simulator.Tests;

public sealed class SimulatorWorkerTests : IDisposable
{
    private readonly string _heartbeat = Path.Combine(Path.GetTempPath(), $"leaddesk-heartbeat-{Guid.NewGuid():N}");

    public void Dispose() => File.Delete(_heartbeat);

    private static SimulatorWorker CreateWorker(string? heartbeatFile)
    {
        var options = Options.Create(new SimulatorOptions
        {
            ApiBaseUrl = new Uri("http://api.test"),
            Authority = new Uri("http://idp.test/realms/leaddesk"),
            ClientId = "leaddesk-booking-platform",
            ClientSecret = "secret",
            Interval = TimeSpan.FromHours(1),
            HeartbeatFile = heartbeatFile,
        });
        // Every request fails, so each tick ends as WillRetry; the heartbeat must still be written.
        var http = new HttpClient(new UnreachableHandler());
        var delivery = new LeadDelivery(
            http, new TokenClient(http, options, TimeProvider.System), new SampleLeads(new Random(1)), options,
            NullLogger<LeadDelivery>.Instance);
        return new SimulatorWorker(delivery, options, TimeProvider.System, NullLogger<SimulatorWorker>.Instance);
    }

    [Fact]
    public async Task Touches_the_heartbeat_file_after_a_tick_even_when_delivery_failed()
    {
        using var worker = CreateWorker(_heartbeat);

        await worker.StartAsync(CancellationToken.None);
        for (var i = 0; i < 100 && !File.Exists(_heartbeat); i++) await Task.Delay(50);
        await worker.StopAsync(CancellationToken.None);

        Assert.True(File.Exists(_heartbeat));
        Assert.True(DateTimeOffset.TryParse(await File.ReadAllTextAsync(_heartbeat), out var written));
        Assert.InRange(written, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task Writes_no_heartbeat_when_none_is_configured()
    {
        using var worker = CreateWorker(null);

        await worker.StartAsync(CancellationToken.None);
        await Task.Delay(300);
        await worker.StopAsync(CancellationToken.None);

        Assert.False(File.Exists(_heartbeat));
    }

    private sealed class UnreachableHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("Connection refused");
    }
}
