using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.DeleteGroceryList;

public sealed class DeleteGroceryListService(IGroceryListRepository listRepository, IGroceryListNotifier notifier)
    : IDeleteGroceryListService
{
    public async Task<Result<Unit>> ExecuteAsync(GroceryListKey request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.HouseholdId, request.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<Unit>(GroceryListErrors.NotFound(request.GroceryListId));
        }

        listRepository.Remove(list);
        await listRepository.SaveChangesAsync(cancellationToken);

        await notifier.GroceryListDeletedAsync(new GroceryListDeletedEvent(list.HouseholdId, list.Id));
        return Unit.Value;
    }
}
