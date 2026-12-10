using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Queries.GetGroceryListById;

public sealed class GetGroceryListByIdQuery(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
    IGroceryCategoryRepository categoryRepository)
    : IGetGroceryListByIdQuery
{
    public async Task<Result<GroceryListDetailResponse>> ExecuteAsync(GroceryListKey request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.HouseholdId, request.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryListDetailResponse>(GroceryListErrors.NotFound(request.GroceryListId));
        }

        var categories = await categoryRepository.GetByListReadOnlyAsync(list.Id, cancellationToken);
        var items = await itemRepository.GetByListAsync(list.Id, cancellationToken);
        return list.ToDetailResponse(categories, items);
    }
}
