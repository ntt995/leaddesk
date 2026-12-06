using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LeadDesk.Simulator;

/// <summary>What one send did.</summary>
public enum DeliveryOutcome
{
    /// <summary>201: LeadDesk stored a new lead.</summary>
    Created,

    /// <summary>200: LeadDesk already had this external ref; nothing changed.</summary>
    AlreadyReceived,

    /// <summary>Not acknowledged (network error, 401 or 5xx): the same lead goes out again next time.</summary>
    WillRetry,

    /// <summary>Refused for good (any other 4xx): the lead is dropped.</summary>
    Dropped,
}

/// <summary>
/// At-least-once delivery, like a real booking platform: a lead stays pending until LeadDesk acknowledges it,
/// and a resend keeps its external ref, so LeadDesk's idempotency stops duplicates. Logs carry the external
/// ref and outcome only, never the lead's personal data.
/// </summary>
public sealed class LeadDelivery(
    HttpClient http,
    TokenClient tokens,
    SampleLeads samples,
    IOptions<SimulatorOptions> options,
    ILogger<LeadDelivery> logger)
{
    private SampleLead? _pending;

    public async Task<DeliveryOutcome> SendNextAsync(CancellationToken cancellationToken)
    {
        var lead = _pending ??= samples.Next();

        HttpStatusCode status;
        try
        {
            var token = await tokens.GetAsync(cancellationToken);
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseUrl!, "/api/leads"))
            {
                Content = JsonContent.Create(lead),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await http.SendAsync(request, cancellationToken);
            status = response.StatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("Lead {ExternalRef} not delivered ({Error}); will retry", lead.ExternalRef, exception.Message);
            return DeliveryOutcome.WillRetry;
        }

        switch (status)
        {
            case HttpStatusCode.Created:
                _pending = null;
                logger.LogInformation("Lead {ExternalRef} created", lead.ExternalRef);
                return DeliveryOutcome.Created;
            case HttpStatusCode.OK:
                _pending = null;
                logger.LogInformation("Lead {ExternalRef} already received", lead.ExternalRef);
                return DeliveryOutcome.AlreadyReceived;
            case HttpStatusCode.Unauthorized:
                tokens.Invalidate();
                logger.LogWarning("Lead {ExternalRef} got 401; will retry with a fresh token", lead.ExternalRef);
                return DeliveryOutcome.WillRetry;
            case >= HttpStatusCode.InternalServerError:
                logger.LogWarning("Lead {ExternalRef} got {StatusCode}; will retry", lead.ExternalRef, (int)status);
                return DeliveryOutcome.WillRetry;
            default:
                _pending = null;
                logger.LogError("Lead {ExternalRef} refused with {StatusCode}; dropped", lead.ExternalRef, (int)status);
                return DeliveryOutcome.Dropped;
        }
    }
}
