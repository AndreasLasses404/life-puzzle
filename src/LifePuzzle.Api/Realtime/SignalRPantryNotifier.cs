using LifePuzzle.Application.Realtime;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Api.Realtime;

public sealed class SignalRPantryNotifier(HouseholdBroadcaster broadcaster) : IPantryNotifier
{
    public Task PantryItemCreatedAsync(PantryItemResponse item) =>
        broadcaster.SendAsync(item.HouseholdId, nameof(IHouseholdClient.PantryItemCreated), client => client.PantryItemCreated(item));

    public Task PantryItemUpdatedAsync(PantryItemResponse item) =>
        broadcaster.SendAsync(item.HouseholdId, nameof(IHouseholdClient.PantryItemUpdated), client => client.PantryItemUpdated(item));

    public Task PantryItemDeletedAsync(PantryItemDeletedEvent deleted) =>
        broadcaster.SendAsync(deleted.HouseholdId, nameof(IHouseholdClient.PantryItemDeleted), client => client.PantryItemDeleted(deleted));
}
