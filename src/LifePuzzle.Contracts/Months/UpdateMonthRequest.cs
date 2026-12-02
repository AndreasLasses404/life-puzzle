using System.ComponentModel.DataAnnotations;
using LifePuzzle.Contracts.Common;

namespace LifePuzzle.Contracts.Months;

public sealed class UpdateMonthRequest
{
    [Money]
    public decimal FoodBudget { get; init; }

    [Required]
    public List<Guid> ParticipantIds { get; init; } = [];
}
