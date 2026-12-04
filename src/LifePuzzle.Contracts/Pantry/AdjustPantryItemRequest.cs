using LifePuzzle.Contracts.Common;

namespace LifePuzzle.Contracts.Pantry;

/// <summary>Adds to (positive) or takes from (negative) the quantity; it never drops below zero.</summary>
public sealed class AdjustPantryItemRequest
{
    [Quantity(IsDelta = true)]
    public decimal Delta { get; init; }
}
