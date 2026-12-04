namespace LifePuzzle.Contracts.Pantry;

/// <summary>Realtime event: an item was removed from the pantry.</summary>
public sealed record PantryItemDeletedEvent(Guid HouseholdId, Guid PantryItemId);
