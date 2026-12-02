using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Months;

public sealed class UpdateMonthRequest
{
    [Range(0, double.MaxValue)]
    public decimal FoodBudget { get; init; }

    [Required]
    public List<Guid> ParticipantIds { get; init; } = [];
}
