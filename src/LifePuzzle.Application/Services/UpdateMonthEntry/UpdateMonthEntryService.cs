using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Entries;

namespace LifePuzzle.Application.Services.UpdateMonthEntry;

public sealed class UpdateMonthEntryService(IMonthRepository monthRepository, IMonthEntryRepository entryRepository, EntryWriteAccess writeAccess) : IUpdateMonthEntryService
{
    public async Task<Result<MonthEntryResponse>> ExecuteAsync(UpdateMonthEntryCommand request, CancellationToken cancellationToken)
    {
        var householdId = request.Key.Scope.HouseholdId;
        var month = await monthRepository.GetAsync(householdId, request.Key.Scope.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<MonthEntryResponse>(MonthErrors.NotFound(request.Key.Scope.MonthId));
        }

        var entry = await entryRepository.GetAsync(month.Id, request.Key.Scope.Kind, request.Key.EntryId, cancellationToken);
        if (entry is null)
        {
            return Result.Failure<MonthEntryResponse>(EntryErrors.NotFound(request.Key.Scope.Kind, request.Key.EntryId));
        }

        // The caller must be allowed to write the entry as it is now and as it would become.
        foreach (var memberId in new[] { entry.MemberId, request.Body.MemberId }.Distinct())
        {
            if (await writeAccess.CheckAsync(householdId, memberId, cancellationToken) is { } forbidden)
            {
                return Result.Failure<MonthEntryResponse>(forbidden);
            }
        }

        if (month.IsSettled)
        {
            return Result.Failure<MonthEntryResponse>(MonthErrors.Settled());
        }

        if (!month.ParticipantIds.Contains(request.Body.MemberId))
        {
            return Result.Failure<MonthEntryResponse>(EntryErrors.MemberNotParticipant(request.Body.MemberId));
        }

        entry.Update(request.Body.MemberId, request.Body.Description, request.Body.Amount);
        month.MarkEdited();
        await entryRepository.SaveChangesAsync(cancellationToken);
        return entry.ToResponse();
    }
}
