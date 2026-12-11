using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.UpdateGroceryItem;

/// <summary>Last write wins: two members changing the same item at once leave the later change.</summary>
public sealed class UpdateGroceryItemService(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
    IGroceryCategoryRepository categoryRepository,
    IPantryItemRepository pantryRepository,
    IGroceryListNotifier notifier)
    : IUpdateGroceryItemService
{
    public async Task<Result<GroceryItemResponse>> ExecuteAsync(UpdateGroceryItemCommand request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.Key.List.HouseholdId, request.Key.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryItemResponse>(GroceryListErrors.NotFound(request.Key.List.GroceryListId));
        }

        if (list.IsDone)
        {
            return Result.Failure<GroceryItemResponse>(GroceryListErrors.Done());
        }

        var item = await itemRepository.GetAsync(list.Id, request.Key.GroceryItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<GroceryItemResponse>(GroceryListErrors.ItemNotFound(request.Key.GroceryItemId));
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

        item.Update(request.Body.Name, request.Body.Quantity, request.Body.IsChecked, category.Value.Category, link.Value);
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
        await notifier.GroceryItemUpdatedAsync(list.HouseholdId, response);
        return response;
    }
}
