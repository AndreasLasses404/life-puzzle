using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Entries;

namespace LifePuzzle.Application.Services.UpdateMonthEntry;

public sealed class UpdateMonthEntryService(IMonthRepository monthRepository, IMonthEntryRepository entryRepository) : IUpdateMonthEntryService
{
    public async Task<Result<MonthEntryResponse>> ExecuteAsync(UpdateMonthEntryCommand request, CancellationToken cancellationToken)
    {
        var month = await monthRepository.GetAsync(request.Key.Scope.HouseholdId, request.Key.Scope.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<MonthEntryResponse>(MonthErrors.NotFound(request.Key.Scope.MonthId));
        }

        var entry = await entryRepository.GetAsync(month.Id, request.Key.Scope.Kind, request.Key.EntryId, cancellationToken);
        if (entry is null)
        {
            return Result.Failure<MonthEntryResponse>(EntryErrors.NotFound(request.Key.Scope.Kind, request.Key.EntryId));
        }

        if (!month.ParticipantIds.Contains(request.Body.MemberId))
        {
            return Result.Failure<MonthEntryResponse>(EntryErrors.MemberNotParticipant(request.Body.MemberId));
        }

        entry.Update(request.Body.MemberId, request.Body.Description, request.Body.Amount);
        await entryRepository.SaveChangesAsync(cancellationToken);
        return entry.ToResponse();
    }
}
