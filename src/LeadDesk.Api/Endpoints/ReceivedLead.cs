namespace LeadDesk.Api.Endpoints;

/// <summary>
/// Response of <c>POST /api/leads</c>. Deliberately no lead fields or status: the booking platform may create
/// leads, not read them.
/// </summary>
public sealed record ReceivedLead(Guid Id, string ExternalRef);
