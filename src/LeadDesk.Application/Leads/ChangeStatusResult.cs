namespace LeadDesk.Application.Leads;

/// <summary>What a manual status change did.</summary>
public enum ChangeStatusResult
{
    NotFound,

    /// <summary>The lead changed since the caller loaded it; nothing was written.</summary>
    Conflict,

    /// <summary>The lead already had that status; nothing was written.</summary>
    Unchanged,

    Changed,
}
