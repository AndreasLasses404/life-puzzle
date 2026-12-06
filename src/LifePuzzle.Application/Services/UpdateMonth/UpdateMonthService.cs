using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.Application.Services.UpdateMonth;

public sealed class UpdateMonthService(IMonthRepository monthRepository, IMemberRepository memberRepository, IMonthEntryRepository entryRepository) : IUpdateMonthService
{
    public async Task<Result<MonthResponse>> ExecuteAsync(UpdateMonthCommand request, CancellationToken cancellationToken)
    {
        var month = await monthRepository.GetAsync(request.Key.HouseholdId, request.Key.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<MonthResponse>(MonthErrors.NotFound(request.Key.MonthId));
        }

        if (month.IsSettled)
        {
            return Result.Failure<MonthResponse>(MonthErrors.Settled());
        }

        var participantIds = request.Body.ParticipantIds.Distinct().ToList();
        var memberIds = await memberRepository.GetIdsAsync(request.Key.HouseholdId, cancellationToken);
        if (ParticipantRules.Validate(participantIds, memberIds) is { } error)
        {
            return Result.Failure<MonthResponse>(error);
        }

        var withEntries = await entryRepository.GetMemberIdsWithEntriesAsync(month.Id, cancellationToken);
        var blocked = month.ParticipantIds.Except(participantIds).Where(withEntries.Contains).ToList();
        if (blocked.Count > 0)
        {
            return Result.Failure<MonthResponse>(MonthErrors.ParticipantHasEntries(blocked));
        }

        month.Update(request.Body.FoodBudget, participantIds);
        month.MarkEdited();
        await monthRepository.SaveChangesAsync(cancellationToken);
        return month.ToResponse();
    }
}
