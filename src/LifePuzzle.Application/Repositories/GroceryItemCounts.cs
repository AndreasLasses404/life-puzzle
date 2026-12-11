namespace LifePuzzle.Application.Repositories;

/// <summary>How many items a grocery list has, and how many of them are ticked.</summary>
public sealed record GroceryItemCounts(int Total, int Checked)
{
    public static readonly GroceryItemCounts None = new(0, 0);
}
