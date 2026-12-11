using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.CreateGroceryList;

/// <summary>
/// Creates a grocery list, empty or as a copy of another list of the same household. A copy carries every item
/// (name, category, quantity, pantry link) unticked and in the source order; the shopper is not copied and the
/// source is left untouched. The list and its items are saved together.
/// </summary>
public sealed class CreateGroceryListService(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
    IGroceryListNotifier notifier)
    : ICreateGroceryListService
{
    public async Task<Result<GroceryListResponse>> ExecuteAsync(CreateGroceryListCommand request, CancellationToken cancellationToken)
    {
        // The name is validated first, so a bad name keeps failing the same way whether or not a source is given.
        var list = GroceryList.Create(request.HouseholdId, request.Body.Name);

        var copies = new List<GroceryItem>();
        if (request.Body.CopyFromListId is { } sourceId)
        {
            var source = await listRepository.GetAsync(request.HouseholdId, sourceId, cancellationToken);
            if (source is null)
            {
                return Result.Failure<GroceryListResponse>(GroceryListErrors.CopySourceNotFound(sourceId));
            }

            var sourceItems = await itemRepository.GetByListAsync(source.Id, cancellationToken);

            // Every entity saved in one SaveChanges gets the same CreatedAtUtc, so the display order falls back to the
            // item id. Version 7 ids with a millisecond step per item sort (bytewise, as Postgres compares uuids) in
            // source order; plain CreateVersion7() is not monotonic within one millisecond.
            var baseTime = DateTimeOffset.UtcNow;
            for (var i = 0; i < sourceItems.Count; i++)
            {
                var item = sourceItems[i];
                var link = item.PantryItemId is { } pantryItemId && item.PantryQuantity is { } pantryQuantity
                    ? new PantryLink(pantryItemId, pantryQuantity)
                    : null;
                copies.Add(GroceryItem.CreateWithId(
                    Guid.CreateVersion7(baseTime.AddMilliseconds(i)),
                    list.Id,
                    item.Name,
                    item.Quantity,
                    item.Category,
                    link));
            }
        }

        listRepository.Add(list);
        copies.ForEach(itemRepository.Add);
        // Both repositories share the request's unit of work: the list and its items are saved together.
        await listRepository.SaveChangesAsync(cancellationToken);

        var response = list.ToResponse();
        await notifier.GroceryListCreatedAsync(response);
        foreach (var copy in copies)
        {
            await notifier.GroceryItemCreatedAsync(list.HouseholdId, copy.ToResponse());
        }

        return response;
    }
}
