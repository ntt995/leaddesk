using System.ComponentModel.DataAnnotations;
using LeadDesk.Domain.Activities;

namespace LeadDesk.Api.Endpoints;

/// <summary>Body of <c>POST /api/leads/{id}/activities</c>. Author and timestamps never come from here.</summary>
public sealed record LogActivityRequest(
    [property: Required, EnumDataType(typeof(ActivityType))] ActivityType? Type,
    [property: Required, MaxLength(Activity.NoteMaxLength)] string? Note,
    [property: Required] DateTimeOffset? OccurredAt);
