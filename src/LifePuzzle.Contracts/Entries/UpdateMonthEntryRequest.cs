using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Entries;

public sealed class UpdateMonthEntryRequest
{
    [Required]
    public Guid MemberId { get; init; }

    [Required]
    [MaxLength(200)]
    public string Description { get; init; } = string.Empty;

    [Range(typeof(decimal), "0.01", "79228162514264337593543950335", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal Amount { get; init; }
}
