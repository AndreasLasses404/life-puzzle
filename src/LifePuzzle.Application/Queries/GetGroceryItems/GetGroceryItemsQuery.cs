using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Queries.GetGroceryItems;

public sealed class GetGroceryItemsQuery(IGroceryListRepository listRepository, IGroceryItemRepository itemRepository)
    : IGetGroceryItemsQuery
{
    public async Task<Result<PagedResponse<GroceryItemResponse>>> ExecuteAsync(GetGroceryItemsRequest request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.List.HouseholdId, request.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<PagedResponse<GroceryItemResponse>>(GroceryListErrors.NotFound(request.List.GroceryListId));
        }

        var page = await itemRepository.GetPagedAsync(
            list.Id,
            request.Paging.SkipCount,
            request.Paging.NormalizedPageSize,
            cancellationToken);
        return page.ToPagedResponse(request.Paging, GroceryListMapping.ToResponse);
    }
}
