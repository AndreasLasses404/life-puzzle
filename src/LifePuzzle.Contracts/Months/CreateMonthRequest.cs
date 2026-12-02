using System.ComponentModel.DataAnnotations;
using LifePuzzle.Contracts.Common;

namespace LifePuzzle.Contracts.Months;

public sealed class CreateMonthRequest
{
    [Range(2000, 2100)]
    public int Year { get; init; }

    [Range(1, 12)]
    public int Month { get; init; }

    [Money]
    public decimal FoodBudget { get; init; }

    /// <summary>The members taking part in this month. When omitted, all current household members take part.</summary>
    public List<Guid>? ParticipantIds { get; init; }
}
