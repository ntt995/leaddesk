using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LeadDesk.Simulator;

/// <summary>
/// Sends one lead on start, then one every <see cref="SimulatorOptions.Interval"/>. After each tick, whatever its
/// outcome, it touches <see cref="SimulatorOptions.HeartbeatFile"/> when one is set, so a container health check
/// can tell the loop is alive.
/// </summary>
public sealed class SimulatorWorker(
    LeadDelivery delivery, IOptions<SimulatorOptions> options, TimeProvider clock, ILogger<SimulatorWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.Interval, clock);
        do
        {
            await delivery.SendNextAsync(stoppingToken);
            await WriteHeartbeatAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task WriteHeartbeatAsync(CancellationToken cancellationToken)
    {
        if (options.Value.HeartbeatFile is not { Length: > 0 } path)
        {
            return;
        }

        try
        {
            await File.WriteAllTextAsync(path, clock.GetUtcNow().ToString("O"), cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Heartbeat file {HeartbeatFile} not written: {Error}", path, exception.Message);
        }
    }
}
