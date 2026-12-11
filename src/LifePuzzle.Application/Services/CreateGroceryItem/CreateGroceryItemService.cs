using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.Common;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.CreateGroceryItem;

public sealed class CreateGroceryItemService(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
    IGroceryCategoryRepository categoryRepository,
    IPantryItemRepository pantryRepository,
    IGroceryListNotifier notifier)
    : ICreateGroceryItemService
{
    public async Task<Result<GroceryItemResponse>> ExecuteAsync(CreateGroceryItemCommand request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.List.HouseholdId, request.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryItemResponse>(GroceryListErrors.NotFound(request.List.GroceryListId));
        }

        if (list.IsDone)
        {
            return Result.Failure<GroceryItemResponse>(GroceryListErrors.Done());
        }

        // A soft limit: two simultaneous adds to a full list can overshoot it by one, which is harmless.
        if (await itemRepository.CountAsync(list.Id, cancellationToken) >= GroceryList.MaxItems)
        {
            return Result.Failure<GroceryItemResponse>(GroceryListErrors.Full());
        }

        var link = await pantryRepository.ResolvePantryLinkAsync(
            list.HouseholdId,
            request.Body.PantryItemId,
            request.Body.PantryQuantity,
            cancellationToken);
        if (link.IsFailure)
        {
            return Result.Failure<GroceryItemResponse>(link.Error!);
        }

        // An unknown category name adds a category, saved together with the item or not at all.
        var category = await categoryRepository.ResolveCategoryAsync(list.Id, request.Body.Category, cancellationToken);
        if (category.IsFailure)
        {
            return Result.Failure<GroceryItemResponse>(category.Error!);
        }

        // A new item goes to the end of its category's group.
        var position = await itemRepository.GetNextPositionAsync(list.Id, category.Value.Category?.Id, cancellationToken);
        var item = GroceryItem.Create(list.Id, request.Body.Name, request.Body.Quantity, category.Value.Category, link.Value, position);
        itemRepository.Add(item);
        try
        {
            await itemRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            // Another request created the same category name, or deleted the category this item links to.
            return Result.Failure<GroceryItemResponse>(GroceryListErrors.CategoryConflict());
        }

        if (category.Value is { Created: true, Category: { } created })
        {
            await notifier.GroceryCategoryCreatedAsync(list.HouseholdId, created.ToResponse());
        }

        var response = item.ToResponse();
        await notifier.GroceryItemCreatedAsync(list.HouseholdId, response);
        return response;
    }
}
