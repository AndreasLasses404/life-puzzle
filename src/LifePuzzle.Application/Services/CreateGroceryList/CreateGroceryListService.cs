using LifePuzzle.Application.Common;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.CreateGroceryList;

public sealed class CreateGroceryListService(IGroceryListRepository listRepository, IGroceryListNotifier notifier)
    : ICreateGroceryListService
{
    public async Task<Result<GroceryListResponse>> ExecuteAsync(CreateGroceryListCommand request, CancellationToken cancellationToken)
    {
        var list = GroceryList.Create(request.HouseholdId, request.Body.Name);
        listRepository.Add(list);
        await listRepository.SaveChangesAsync(cancellationToken);

        var response = list.ToResponse();
        await notifier.GroceryListCreatedAsync(response);
        return response;
    }
}
