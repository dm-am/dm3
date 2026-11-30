namespace DM.Domain.Community.Authorization;

/// <summary>
/// Award actions that require authorization. Reading the active catalog and a
/// person's awards is not here: a profile shows them to everybody.
/// </summary>
public enum AwardIntention
{
    /// <summary>
    /// Read the full catalog of award types and contest series, inactive ones
    /// included, and who was awarded in a series; create, edit and deactivate them
    /// </summary>
    ManageCatalog = 0,

    /// <summary>
    /// Grant an award to a person and revoke it
    /// </summary>
    Grant = 1
}
