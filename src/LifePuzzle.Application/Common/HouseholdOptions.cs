namespace LifePuzzle.Application.Common;

/// <summary>Bound from configuration section <see cref="SectionName"/>.</summary>
public sealed class HouseholdOptions
{
    public const string SectionName = "Households";

    /// <summary>Emails allowed to create households. Empty means nobody can.</summary>
    public List<string> CreatorEmails { get; init; } = [];
}
