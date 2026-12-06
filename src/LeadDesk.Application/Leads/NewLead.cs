namespace LeadDesk.Application.Leads;

/// <summary>A lead as the booking platform sent it, already validated and trimmed.</summary>
public sealed record NewLead(
    string ExternalRef,
    string Source,
    string FullName,
    string Phone,
    string Email,
    string ServiceInterest,
    string? Message);
