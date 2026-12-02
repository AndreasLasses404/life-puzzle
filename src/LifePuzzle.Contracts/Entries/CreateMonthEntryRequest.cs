using System.ComponentModel.DataAnnotations;
using LifePuzzle.Contracts.Common;

namespace LifePuzzle.Contracts.Entries;

public sealed class CreateMonthEntryRequest
{
    [Required]
    public Guid MemberId { get; init; }

    [Required]
    [MaxLength(200)]
    public string Description { get; init; } = string.Empty;

    [Money(AllowZero = false)]
    public decimal Amount { get; init; }
}
