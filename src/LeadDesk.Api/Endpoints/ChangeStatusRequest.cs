using System.ComponentModel.DataAnnotations;
using LeadDesk.Domain.Leads;

namespace LeadDesk.Api.Endpoints;

/// <summary>Body of <c>PATCH /api/leads/{id}/status</c>. <c>Version</c> is the lead's version as the caller loaded it.</summary>
public sealed record ChangeStatusRequest(
    [property: Required, EnumDataType(typeof(LeadStatus))] LeadStatus? Status,
    [property: Required] uint? Version);
