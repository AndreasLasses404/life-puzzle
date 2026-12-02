using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Households;

public sealed class UpdateHouseholdRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;
}
