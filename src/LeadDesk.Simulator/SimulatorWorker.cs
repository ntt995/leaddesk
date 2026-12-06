using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LeadDesk.Simulator;

/// <summary>Sends one lead on start, then one every <see cref="SimulatorOptions.Interval"/>.</summary>
public sealed class SimulatorWorker(LeadDelivery delivery, IOptions<SimulatorOptions> options, TimeProvider clock)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.Interval, clock);
        do
        {
            await delivery.SendNextAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
