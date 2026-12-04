using LifePuzzle.Application.Realtime;
using LifePuzzle.Contracts.GroceryLists;
using Microsoft.AspNetCore.SignalR;

namespace LifePuzzle.Api.Realtime;

/// <summary>
/// Sends grocery list changes to the household's group on <see cref="GroceryListHub"/>. A failed send
/// is logged, not thrown: the change is already saved and clients catch up by refetching on reconnect.
/// </summary>
public sealed class SignalRGroceryListNotifier(
    IHubContext<GroceryListHub, IGroceryListClient> hubContext,
    ILogger<SignalRGroceryListNotifier> logger)
    : IGroceryListNotifier
{
    public Task GroceryListCreatedAsync(GroceryListResponse groceryList) =>
        SendAsync(groceryList.HouseholdId, nameof(IGroceryListClient.GroceryListCreated), client => client.GroceryListCreated(groceryList));

    public Task GroceryListUpdatedAsync(GroceryListResponse groceryList) =>
        SendAsync(groceryList.HouseholdId, nameof(IGroceryListClient.GroceryListUpdated), client => client.GroceryListUpdated(groceryList));

    public Task GroceryListDeletedAsync(GroceryListDeletedEvent deleted) =>
        SendAsync(deleted.HouseholdId, nameof(IGroceryListClient.GroceryListDeleted), client => client.GroceryListDeleted(deleted));

    public Task GroceryItemCreatedAsync(Guid householdId, GroceryItemResponse item) =>
        SendAsync(householdId, nameof(IGroceryListClient.GroceryItemCreated), client => client.GroceryItemCreated(item));

    public Task GroceryItemUpdatedAsync(Guid householdId, GroceryItemResponse item) =>
        SendAsync(householdId, nameof(IGroceryListClient.GroceryItemUpdated), client => client.GroceryItemUpdated(item));

    public Task GroceryItemDeletedAsync(GroceryItemDeletedEvent deleted) =>
        SendAsync(deleted.HouseholdId, nameof(IGroceryListClient.GroceryItemDeleted), client => client.GroceryItemDeleted(deleted));

    private async Task SendAsync(Guid householdId, string eventName, Func<IGroceryListClient, Task> send)
    {
        try
        {
            await send(hubContext.Clients.Group(GroceryListHub.HouseholdGroup(householdId)));
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not send {EventName} to household {HouseholdId}", eventName, householdId);
        }
    }
}
