using LifePuzzle.Application.Realtime;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Api.Realtime;

public sealed class SignalRGroceryListNotifier(HouseholdBroadcaster broadcaster) : IGroceryListNotifier
{
    public Task GroceryListCreatedAsync(GroceryListResponse groceryList) =>
        broadcaster.SendAsync(groceryList.HouseholdId, nameof(IHouseholdClient.GroceryListCreated), client => client.GroceryListCreated(groceryList));

    public Task GroceryListUpdatedAsync(GroceryListResponse groceryList) =>
        broadcaster.SendAsync(groceryList.HouseholdId, nameof(IHouseholdClient.GroceryListUpdated), client => client.GroceryListUpdated(groceryList));

    public Task GroceryListDeletedAsync(GroceryListDeletedEvent deleted) =>
        broadcaster.SendAsync(deleted.HouseholdId, nameof(IHouseholdClient.GroceryListDeleted), client => client.GroceryListDeleted(deleted));

    public Task GroceryItemCreatedAsync(Guid householdId, GroceryItemResponse item) =>
        broadcaster.SendAsync(householdId, nameof(IHouseholdClient.GroceryItemCreated), client => client.GroceryItemCreated(item));

    public Task GroceryItemUpdatedAsync(Guid householdId, GroceryItemResponse item) =>
        broadcaster.SendAsync(householdId, nameof(IHouseholdClient.GroceryItemUpdated), client => client.GroceryItemUpdated(item));

    public Task GroceryItemDeletedAsync(GroceryItemDeletedEvent deleted) =>
        broadcaster.SendAsync(deleted.HouseholdId, nameof(IHouseholdClient.GroceryItemDeleted), client => client.GroceryItemDeleted(deleted));

    public Task GroceryCategoryCreatedAsync(Guid householdId, GroceryCategoryResponse category) =>
        broadcaster.SendAsync(householdId, nameof(IHouseholdClient.GroceryCategoryCreated), client => client.GroceryCategoryCreated(category));

    public Task GroceryCategoryUpdatedAsync(Guid householdId, GroceryCategoryResponse category) =>
        broadcaster.SendAsync(householdId, nameof(IHouseholdClient.GroceryCategoryUpdated), client => client.GroceryCategoryUpdated(category));

    public Task GroceryCategoryDeletedAsync(GroceryCategoryDeletedEvent deleted) =>
        broadcaster.SendAsync(deleted.HouseholdId, nameof(IHouseholdClient.GroceryCategoryDeleted), client => client.GroceryCategoryDeleted(deleted));

    public Task GroceryCategoriesReorderedAsync(GroceryCategoriesReorderedEvent reordered) =>
        broadcaster.SendAsync(reordered.HouseholdId, nameof(IHouseholdClient.GroceryCategoriesReordered), client => client.GroceryCategoriesReordered(reordered));

    public Task GroceryItemsReorderedAsync(GroceryItemsReorderedEvent reordered) =>
        broadcaster.SendAsync(reordered.HouseholdId, nameof(IHouseholdClient.GroceryItemsReordered), client => client.GroceryItemsReordered(reordered));
}
