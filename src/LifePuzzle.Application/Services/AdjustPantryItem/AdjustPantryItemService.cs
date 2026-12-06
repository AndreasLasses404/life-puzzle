using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Services.AdjustPantryItem;

/// <summary>
/// Counts an item up or down. The item's row version makes a concurrent change fail with a conflict
/// instead of one of the two adjustments being silently lost.
/// </summary>
public sealed class AdjustPantryItemService(
    IPantryItemRepository itemRepository,
    IPantryNotifier notifier,
    TimeProvider timeProvider)
    : IAdjustPantryItemService
{
    public async Task<Result<PantryItemResponse>> ExecuteAsync(AdjustPantryItemCommand request, CancellationToken cancellationToken)
    {
        var item = await itemRepository.GetAsync(request.Key.HouseholdId, request.Key.PantryItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<PantryItemResponse>(PantryErrors.NotFound(request.Key.PantryItemId));
        }

        item.Adjust(request.Body.Delta);
        try
        {
            await itemRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            return Result.Failure<PantryItemResponse>(PantryErrors.ChangedConcurrently(item.Id));
        }

        var response = item.ToResponse(timeProvider.Today());
        await notifier.PantryItemUpdatedAsync(response);
        return response;
    }
}
