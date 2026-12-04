using LifePuzzle.Application.Common;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Queries.GetGroceryLists;

public sealed class GetGroceryListsQuery(IGroceryListRepository listRepository) : IGetGroceryListsQuery
{
    public async Task<Result<PagedResponse<GroceryListResponse>>> ExecuteAsync(GetGroceryListsRequest request, CancellationToken cancellationToken)
    {
        var page = await listRepository.GetPagedAsync(
            request.HouseholdId,
            request.Paging.SkipCount,
            request.Paging.NormalizedPageSize,
            cancellationToken);
        return page.ToPagedResponse(request.Paging, GroceryListMapping.ToResponse);
    }
}
