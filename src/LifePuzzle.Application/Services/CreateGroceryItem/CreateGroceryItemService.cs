using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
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

        var category = GroceryListMapping.ParseCategory(request.Body.Category);
        var position = await itemRepository.GetNextPositionAsync(list.Id, category, cancellationToken);
        var item = GroceryItem.Create(list.Id, request.Body.Name, request.Body.Quantity, category, link.Value, position);
        itemRepository.Add(item);
        await itemRepository.SaveChangesAsync(cancellationToken);

        var response = item.ToResponse();
        await notifier.GroceryItemCreatedAsync(list.HouseholdId, response);
        return response;
    }
}
