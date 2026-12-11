using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Services.PutAwayGroceryList;

/// <summary>
/// "We're home": every ticked item linked to the pantry adds its quantity there, and every ticked item leaves
/// the list. All or nothing: if the list or a pantry item changes concurrently (e.g. a double submit), nothing
/// is put away, so nothing is counted twice.
/// </summary>
public sealed class PutAwayGroceryListService(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
    IPantryItemRepository pantryRepository,
    IGroceryListNotifier groceryNotifier,
    IPantryNotifier pantryNotifier,
    TimeProvider timeProvider)
    : IPutAwayGroceryListService
{
    public async Task<Result<PutAwayResponse>> ExecuteAsync(GroceryListKey request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.HouseholdId, request.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<PutAwayResponse>(GroceryListErrors.NotFound(request.GroceryListId));
        }

        if (list.IsDone)
        {
            return Result.Failure<PutAwayResponse>(GroceryListErrors.Done());
        }

        // The shopper is home: whatever is ticked, a successful put-away ends the shopping trip.
        var previousShopper = list.ShopperMemberId;
        var hadShopper = previousShopper is not null;
        list.SetShopper(null);

        var ticked = await itemRepository.GetCheckedAsync(list.Id, cancellationToken);
        if (ticked.Count == 0)
        {
            if (hadShopper)
            {
                try
                {
                    await listRepository.SaveChangesAsync(cancellationToken);
                }
                catch (PersistenceConflictException)
                {
                    list.SetShopper(previousShopper);
                    return Result.Failure<PutAwayResponse>(GroceryListErrors.PutAwayConflict());
                }

                await groceryNotifier.GroceryListUpdatedAsync(list.ToResponse(await itemRepository.GetCountsAsync(list.Id, cancellationToken)));
            }

            return new PutAwayResponse([], []);
        }

        var restock = ticked
            .Where(i => i.PantryItemId is not null && i.PantryQuantity is not null)
            .GroupBy(i => i.PantryItemId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.PantryQuantity!.Value));
        var pantryItems = await pantryRepository.GetManyAsync(list.HouseholdId, restock.Keys, cancellationToken);
        foreach (var pantryItem in pantryItems)
        {
            pantryItem.Adjust(restock[pantryItem.Id]);
        }

        itemRepository.RemoveRange(ticked);
        try
        {
            // Both repositories share the request's unit of work, so the pantry and the list change together.
            await itemRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            list.SetShopper(previousShopper);
            return Result.Failure<PutAwayResponse>(GroceryListErrors.PutAwayConflict());
        }

        var today = timeProvider.Today();
        var restocked = pantryItems.Select(i => i.ToResponse(today)).ToList();
        foreach (var pantryItem in restocked)
        {
            await pantryNotifier.PantryItemUpdatedAsync(pantryItem);
        }

        var removedIds = ticked.Select(i => i.Id).ToList();
        foreach (var removedId in removedIds)
        {
            await groceryNotifier.GroceryItemDeletedAsync(new GroceryItemDeletedEvent(list.HouseholdId, list.Id, removedId));
        }

        if (hadShopper)
        {
            await groceryNotifier.GroceryListUpdatedAsync(list.ToResponse(await itemRepository.GetCountsAsync(list.Id, cancellationToken)));
        }

        return new PutAwayResponse(restocked, removedIds);
    }
}
