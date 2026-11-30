namespace DM.Domain.Community.Authorization;

/// <summary>
/// Achievement actions that require authorization. Reading the active catalog
/// and a person's achievements is not here: a profile shows them to everybody.
/// </summary>
public enum AchievementIntention
{
    /// <summary>
    /// Read the full catalog of categories and tiers, inactive ones included;
    /// edit a category, create, edit and delete a tier
    /// </summary>
    ManageCatalog = 0
}
