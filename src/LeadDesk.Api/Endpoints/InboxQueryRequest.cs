using System.ComponentModel.DataAnnotations;
using LeadDesk.Domain.Leads;

namespace LeadDesk.Api.Endpoints;

/// <summary>
/// Query string of <c>GET /api/leads</c>, bound with <c>[AsParameters]</c>. Every value is optional.
/// <c>Status</c> binds as text so an unknown name reaches validation and gets an <c>errors.status</c> entry;
/// bound as the enum, it would fail binding with a bare 400 instead.
/// </summary>
public sealed record InboxQueryRequest(
    [EnumDataType(typeof(LeadStatus))] string? Status,
    [MaxLength(100)] string? Q,
    [Range(1, 10000)] int? Page,
    [Range(1, 100)] int? PageSize);
