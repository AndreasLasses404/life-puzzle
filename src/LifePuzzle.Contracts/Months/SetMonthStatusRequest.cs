using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Months;

public sealed class SetMonthStatusRequest
{
    /// <summary>"Settled" marks all the month's payments as done and locks it; "Open" unlocks it again.</summary>
    [Required]
    [AllowedValues("Open", "Settled")]
    public string Status { get; init; } = string.Empty;
}
