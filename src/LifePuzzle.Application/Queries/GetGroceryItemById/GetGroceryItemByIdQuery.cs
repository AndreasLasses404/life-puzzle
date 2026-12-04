using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Queries.GetGroceryItemById;

public sealed class GetGroceryItemByIdQuery(IGroceryListRepository listRepository, IGroceryItemRepository itemRepository)
    : IGetGroceryItemByIdQuery
{
    public async Task<Result<GroceryItemResponse>> ExecuteAsync(GroceryItemKey request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.List.HouseholdId, request.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryItemResponse>(GroceryListErrors.NotFound(request.List.GroceryListId));
        }

        var item = await itemRepository.GetAsync(list.Id, request.GroceryItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<GroceryItemResponse>(GroceryListErrors.ItemNotFound(request.GroceryItemId));
        }

        return item.ToResponse();
    }
}
