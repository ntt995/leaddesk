using System.ComponentModel.DataAnnotations;

namespace LeadDesk.Api.Endpoints;

/// <summary>
/// Body of <c>POST /api/leads</c>, sent by the booking platform. Id, status and timestamps never come from here.
/// <c>[Required]</c> also rejects whitespace-only strings, so every required value is non-blank.
/// </summary>
public sealed record ReceiveLeadRequest(
    [property: Required, MaxLength(ReceiveLeadRequest.ExternalRefMaxLength)] string? ExternalRef,
    [property: Required, MaxLength(ReceiveLeadRequest.SourceMaxLength)] string? Source,
    [property: Required, MaxLength(ReceiveLeadRequest.FullNameMaxLength)] string? FullName,
    [property: Required, MaxLength(ReceiveLeadRequest.PhoneMaxLength)] string? Phone,
    [property: Required, MaxLength(ReceiveLeadRequest.EmailMaxLength), EmailAddress] string? Email,
    [property: Required, MaxLength(ReceiveLeadRequest.ServiceInterestMaxLength)] string? ServiceInterest,
    [property: MaxLength(ReceiveLeadRequest.MessageMaxLength)] string? Message)
{
    public const int ExternalRefMaxLength = 100;
    public const int SourceMaxLength = 50;
    public const int FullNameMaxLength = 200;
    public const int PhoneMaxLength = 50;
    public const int EmailMaxLength = 254;
    public const int ServiceInterestMaxLength = 200;
    public const int MessageMaxLength = 2000;
}
