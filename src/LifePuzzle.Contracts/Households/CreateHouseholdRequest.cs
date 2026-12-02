using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Households;

public sealed class CreateHouseholdRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;
}
