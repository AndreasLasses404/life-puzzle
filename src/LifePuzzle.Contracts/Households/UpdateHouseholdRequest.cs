using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Households;

public sealed class UpdateHouseholdRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;

    /// <summary>Three-letter uppercase ISO 4217 code, e.g. "EUR". Omit it to keep the current currency. Stored amounts are not converted.</summary>
    [StringLength(3, MinimumLength = 3)] // RegularExpression alone accepts an empty string
    [RegularExpression("^[A-Z]{3}$")]
    public string? Currency { get; init; }
}
