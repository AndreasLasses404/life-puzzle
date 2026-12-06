using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Domain.Entries;

namespace LifePuzzle.Application.Services.CreateMonthEntry;

public sealed class CreateMonthEntryService(IMonthRepository monthRepository, IMonthEntryRepository entryRepository, EntryWriteAccess writeAccess) : ICreateMonthEntryService
{
    public async Task<Result<MonthEntryResponse>> ExecuteAsync(CreateMonthEntryCommand request, CancellationToken cancellationToken)
    {
        var month = await monthRepository.GetAsync(request.Scope.HouseholdId, request.Scope.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<MonthEntryResponse>(MonthErrors.NotFound(request.Scope.MonthId));
        }

        if (await writeAccess.CheckAsync(request.Scope.HouseholdId, request.Body.MemberId, cancellationToken) is { } forbidden)
        {
            return Result.Failure<MonthEntryResponse>(forbidden);
        }

        if (month.IsSettled)
        {
            return Result.Failure<MonthEntryResponse>(MonthErrors.Settled());
        }

        if (!month.ParticipantIds.Contains(request.Body.MemberId))
        {
            return Result.Failure<MonthEntryResponse>(EntryErrors.MemberNotParticipant(request.Body.MemberId));
        }

        var entry = MonthEntry.Create(month.Id, request.Scope.Kind, request.Body.MemberId, request.Body.Description, request.Body.Amount);
        month.MarkEdited();
        entryRepository.Add(entry);

        // Both repositories share the request's unit of work, so this also saves the month's status change.
        await entryRepository.SaveChangesAsync(cancellationToken);
        return entry.ToResponse();
    }
}
