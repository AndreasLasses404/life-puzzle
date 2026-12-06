using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Households;

public sealed class CreateHouseholdRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;

    /// <summary>Three-letter uppercase ISO 4217 code amounts are shown in, e.g. "SEK" (the default). Nothing is converted.</summary>
    [StringLength(3, MinimumLength = 3)] // RegularExpression alone accepts an empty string
    [RegularExpression("^[A-Z]{3}$")]
    public string? Currency { get; init; }
}
