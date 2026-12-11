using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.SetGroceryListStatus;

/// <summary>
/// Marks a list done (recording when and by which member) or reopens it. Setting the status the list already has
/// changes nothing and sends no realtime event.
/// </summary>
public sealed class SetGroceryListStatusService(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
    IMemberRepository memberRepository,
    ICurrentUser currentUser,
    IGroceryListNotifier notifier,
    TimeProvider timeProvider)
    : ISetGroceryListStatusService
{
    public async Task<Result<GroceryListResponse>> ExecuteAsync(SetGroceryListStatusCommand request, CancellationToken cancellationToken)
    {
        if (!GroceryListStatusParser.TryParse(request.Body.Status, out var status))
        {
            return Result.Failure<GroceryListResponse>(GroceryListErrors.InvalidStatus(request.Body.Status));
        }

        var list = await listRepository.GetAsync(request.Key.HouseholdId, request.Key.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryListResponse>(GroceryListErrors.NotFound(request.Key.GroceryListId));
        }

        if (list.Status == status)
        {
            return list.ToResponse(await itemRepository.GetCountsAsync(list.Id, cancellationToken));
        }

        if (status == GroceryListStatus.Done)
        {
            var caller = await memberRepository.GetMembershipAsync(request.Key.HouseholdId, currentUser.UserId, cancellationToken);
            if (caller is null)
            {
                return Result.Failure<GroceryListResponse>(HouseholdErrors.NotFound(request.Key.HouseholdId));
            }

            list.MarkDone(caller.MemberId, timeProvider.GetUtcNow());
        }
        else
        {
            list.Reopen();
        }

        await listRepository.SaveChangesAsync(cancellationToken);

        var response = list.ToResponse(await itemRepository.GetCountsAsync(list.Id, cancellationToken));
        await notifier.GroceryListUpdatedAsync(response);
        return response;
    }
}
