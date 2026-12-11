namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>A category of a grocery list. <c>Position</c> is its zero-based place in the list's category order.</summary>
public sealed record GroceryCategoryResponse(Guid Id, Guid GroceryListId, string Name, int Position);
