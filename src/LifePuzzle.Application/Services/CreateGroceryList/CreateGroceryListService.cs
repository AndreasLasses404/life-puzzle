using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.CreateGroceryList;

/// <summary>
/// Creates a grocery list, empty or as a copy of another list of the same household. A copy gets its own copy of
/// every source category (same names and order) and every item (name, category, quantity, pantry link) unticked and
/// in the source order; the shopper is not copied and the source is left untouched. The list, its categories and its
/// items are saved together.
/// </summary>
public sealed class CreateGroceryListService(
    IGroceryListRepository listRepository,
    IGroceryCategoryRepository categoryRepository,
    IGroceryItemRepository itemRepository,
    IGroceryListNotifier notifier)
    : ICreateGroceryListService
{
    public async Task<Result<GroceryListResponse>> ExecuteAsync(CreateGroceryListCommand request, CancellationToken cancellationToken)
    {
        // The name is validated first, so a bad name keeps failing the same way whether or not a source is given.
        var list = GroceryList.Create(request.HouseholdId, request.Body.Name);

        var categoryCopies = new List<GroceryCategory>();
        var copies = new List<GroceryItem>();
        if (request.Body.CopyFromListId is { } sourceId)
        {
            var source = await listRepository.GetAsync(request.HouseholdId, sourceId, cancellationToken);
            if (source is null)
            {
                return Result.Failure<GroceryListResponse>(GroceryListErrors.CopySourceNotFound(sourceId));
            }

            var sourceCategories = await categoryRepository.GetByListReadOnlyAsync(source.Id, cancellationToken);
            var categoryMap = new Dictionary<Guid, GroceryCategory>();
            foreach (var category in sourceCategories)
            {
                var categoryCopy = GroceryCategory.Create(list.Id, category.Name, category.Position);
                categoryCopies.Add(categoryCopy);
                categoryMap[category.Id] = categoryCopy;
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
                    item.CategoryId is { } categoryId ? categoryMap[categoryId] : null,
                    link,
                    item.Position));
            }
        }

        listRepository.Add(list);
        categoryCopies.ForEach(categoryRepository.Add);
        copies.ForEach(itemRepository.Add);
        // The repositories share the request's unit of work: the list, its categories and its items are saved together.
        await listRepository.SaveChangesAsync(cancellationToken);

        // Copied items are never ticked.
        var response = list.ToResponse(new GroceryItemCounts(copies.Count, 0));
        await notifier.GroceryListCreatedAsync(response);
        foreach (var categoryCopy in categoryCopies)
        {
            await notifier.GroceryCategoryCreatedAsync(list.HouseholdId, categoryCopy.ToResponse());
        }

        foreach (var copy in copies)
        {
            await notifier.GroceryItemCreatedAsync(list.HouseholdId, copy.ToResponse());
        }

        return response;
    }
}
