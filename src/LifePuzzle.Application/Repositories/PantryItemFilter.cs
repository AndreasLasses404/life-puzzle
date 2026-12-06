using LifePuzzle.Domain.Pantry;

namespace LifePuzzle.Application.Repositories;

/// <summary>
/// Which pantry items a list returns; every condition that is switched on must hold (AND).
/// </summary>
/// <param name="LowStock">Only items at or below their low stock threshold.</param>
/// <param name="ExpiringSoon">Only items with a best-before date on or before <paramref name="ExpiryCutoff"/>.</param>
/// <param name="NeedsAttention">Only items that are low on stock or expiring soon, expiring ones first.</param>
/// <param name="StoragePlace">Only items kept in this place.</param>
/// <param name="ExpiryCutoff">Today plus <see cref="PantryItem.ExpiringSoonDays"/>; computed by the caller from the clock.</param>
public sealed record PantryItemFilter(
    bool LowStock,
    bool ExpiringSoon,
    bool NeedsAttention,
    StoragePlace? StoragePlace,
    DateOnly ExpiryCutoff);
