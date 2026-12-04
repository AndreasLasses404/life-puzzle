using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Services.DeletePantryItem;

public sealed class DeletePantryItemService(IPantryItemRepository itemRepository, IPantryNotifier notifier)
    : IDeletePantryItemService
{
    public async Task<Result<Unit>> ExecuteAsync(PantryItemKey request, CancellationToken cancellationToken)
    {
        var item = await itemRepository.GetAsync(request.HouseholdId, request.PantryItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<Unit>(PantryErrors.NotFound(request.PantryItemId));
        }

        itemRepository.Remove(item);
        try
        {
            await itemRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            return Result.Failure<Unit>(PantryErrors.ChangedConcurrently(item.Id));
        }

        await notifier.PantryItemDeletedAsync(new PantryItemDeletedEvent(item.HouseholdId, item.Id));
        return Unit.Value;
    }
}
