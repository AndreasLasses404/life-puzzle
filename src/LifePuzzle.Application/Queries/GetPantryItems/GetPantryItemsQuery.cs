using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Pantry;
using LifePuzzle.Domain.Pantry;

namespace LifePuzzle.Application.Queries.GetPantryItems;

public sealed class GetPantryItemsQuery(IPantryItemRepository itemRepository, TimeProvider timeProvider) : IGetPantryItemsQuery
{
    public async Task<Result<PagedResponse<PantryItemResponse>>> ExecuteAsync(GetPantryItemsRequest request, CancellationToken cancellationToken)
    {
        StoragePlace? storagePlace = null;
        if (!string.IsNullOrEmpty(request.StoragePlace))
        {
            if (!Enum.TryParse<StoragePlace>(request.StoragePlace, ignoreCase: false, out var parsed) || !Enum.IsDefined(parsed))
            {
                return Result.Failure<PagedResponse<PantryItemResponse>>(PantryErrors.UnknownStoragePlace(request.StoragePlace));
            }

            storagePlace = parsed;
        }

        var today = timeProvider.Today();
        var filter = new PantryItemFilter(
            request.LowStock,
            request.ExpiringSoon,
            request.NeedsAttention,
            storagePlace,
            today.AddDays(PantryItem.ExpiringSoonDays));

        var page = await itemRepository.GetPagedAsync(
            request.HouseholdId,
            filter,
            request.Paging.SkipCount,
            request.Paging.NormalizedPageSize,
            cancellationToken);
        return page.ToPagedResponse(request.Paging, item => item.ToResponse(today));
    }
}
