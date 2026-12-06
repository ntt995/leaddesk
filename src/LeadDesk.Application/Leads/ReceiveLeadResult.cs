namespace LeadDesk.Application.Leads;

/// <summary>The stored lead for an intake. <c>Created</c> is false when the external ref was already received.</summary>
public sealed record ReceiveLeadResult(Guid Id, string ExternalRef, bool Created);
