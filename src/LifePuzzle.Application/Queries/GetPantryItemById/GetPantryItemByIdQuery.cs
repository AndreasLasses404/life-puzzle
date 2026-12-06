using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Queries.GetPantryItemById;

public sealed class GetPantryItemByIdQuery(IPantryItemRepository itemRepository, TimeProvider timeProvider)
    : IGetPantryItemByIdQuery
{
    public async Task<Result<PantryItemResponse>> ExecuteAsync(PantryItemKey request, CancellationToken cancellationToken)
    {
        var item = await itemRepository.GetAsync(request.HouseholdId, request.PantryItemId, cancellationToken);
        return item is null
            ? Result.Failure<PantryItemResponse>(PantryErrors.NotFound(request.PantryItemId))
            : item.ToResponse(timeProvider.Today());
    }
}
