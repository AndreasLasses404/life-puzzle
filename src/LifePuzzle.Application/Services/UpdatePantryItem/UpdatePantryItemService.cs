using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Services.UpdatePantryItem;

public sealed class UpdatePantryItemService(
    IPantryItemRepository itemRepository,
    IPantryNotifier notifier,
    TimeProvider timeProvider)
    : IUpdatePantryItemService
{
    public async Task<Result<PantryItemResponse>> ExecuteAsync(UpdatePantryItemCommand request, CancellationToken cancellationToken)
    {
        var item = await itemRepository.GetAsync(request.Key.HouseholdId, request.Key.PantryItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<PantryItemResponse>(PantryErrors.NotFound(request.Key.PantryItemId));
        }

        var body = request.Body;
        item.Update(
            body.Name,
            body.Quantity,
            body.Unit,
            PantryMapping.ParseStoragePlace(body.StoragePlace),
            body.FrozenOn,
            body.BestBefore,
            body.LowStockThreshold);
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
