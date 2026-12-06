namespace LeadDesk.Simulator;

/// <summary>The intake body the booking platform sends to <c>POST /api/leads</c>.</summary>
public sealed record SampleLead(
    string ExternalRef,
    string Source,
    string FullName,
    string Phone,
    string Email,
    string ServiceInterest,
    string? Message);
