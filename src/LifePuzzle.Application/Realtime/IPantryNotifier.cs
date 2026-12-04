using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Realtime;

/// <summary>
/// Tells everyone in a household that its pantry changed. Same contract as <see cref="IGroceryListNotifier"/>:
/// called after the change is saved, never throws, takes no cancellation token.
/// </summary>
public interface IPantryNotifier
{
    Task PantryItemCreatedAsync(PantryItemResponse item);

    Task PantryItemUpdatedAsync(PantryItemResponse item);

    Task PantryItemDeletedAsync(PantryItemDeletedEvent deleted);
}
