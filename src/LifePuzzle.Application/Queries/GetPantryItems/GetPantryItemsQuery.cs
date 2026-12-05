using LifePuzzle.Application.Common;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Queries.GetPantryItems;

public sealed class GetPantryItemsQuery(IPantryItemRepository itemRepository) : IGetPantryItemsQuery
{
    public async Task<Result<PagedResponse<PantryItemResponse>>> ExecuteAsync(GetPantryItemsRequest request, CancellationToken cancellationToken)
    {
        var page = await itemRepository.GetPagedAsync(
            request.HouseholdId,
            request.LowStockOnly,
            request.Paging.SkipCount,
            request.Paging.NormalizedPageSize,
            cancellationToken);
        return page.ToPagedResponse(request.Paging, PantryMapping.ToResponse);
    }
}
