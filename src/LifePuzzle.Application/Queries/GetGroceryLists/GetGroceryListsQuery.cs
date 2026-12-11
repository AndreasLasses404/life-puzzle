using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.SetGroceryListStatus;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Queries.GetGroceryLists;

public sealed class GetGroceryListsQuery(IGroceryListRepository listRepository, IGroceryItemRepository itemRepository)
    : IGetGroceryListsQuery
{
    public async Task<Result<PagedResponse<GroceryListResponse>>> ExecuteAsync(GetGroceryListsRequest request, CancellationToken cancellationToken)
    {
        GroceryListStatus? status = null;
        if (request.Status is not null)
        {
            if (!GroceryListStatusParser.TryParse(request.Status, out var parsed))
            {
                return Result.Failure<PagedResponse<GroceryListResponse>>(GroceryListErrors.InvalidStatus(request.Status));
            }

            status = parsed;
        }

        var page = await listRepository.GetPagedAsync(
            request.HouseholdId,
            status,
            request.Paging.SkipCount,
            request.Paging.NormalizedPageSize,
            cancellationToken);
        var counts = await itemRepository.GetCountsAsync(page.Items.Select(l => l.Id).ToList(), cancellationToken);
        return page.ToPagedResponse(request.Paging, list => list.ToResponse(counts.GetValueOrDefault(list.Id, GroceryItemCounts.None)));
    }
}
