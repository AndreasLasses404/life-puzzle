using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.SetGroceryListShopper;

/// <summary>Records which household member is out shopping for a list (or that nobody is). Last write wins.</summary>
public sealed class SetGroceryListShopperService(
    IGroceryListRepository listRepository,
    IMemberRepository memberRepository,
    IGroceryItemRepository itemRepository,
    IGroceryListNotifier notifier)
    : ISetGroceryListShopperService
{
    public async Task<Result<GroceryListResponse>> ExecuteAsync(SetGroceryListShopperCommand request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.Key.HouseholdId, request.Key.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryListResponse>(GroceryListErrors.NotFound(request.Key.GroceryListId));
        }

        if (list.IsDone)
        {
            return Result.Failure<GroceryListResponse>(GroceryListErrors.Done());
        }

        if (request.Body.MemberId is { } memberId
            && !(await memberRepository.GetIdsAsync(request.Key.HouseholdId, cancellationToken)).Contains(memberId))
        {
            return Result.Failure<GroceryListResponse>(GroceryListErrors.InvalidShopper(memberId));
        }

        list.SetShopper(request.Body.MemberId);
        await listRepository.SaveChangesAsync(cancellationToken);

        var response = list.ToResponse(await itemRepository.GetCountsAsync(list.Id, cancellationToken));
        await notifier.GroceryListUpdatedAsync(response);
        return response;
    }
}
