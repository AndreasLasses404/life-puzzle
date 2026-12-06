using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;

namespace LifePuzzle.Application.Services.DeleteMonthEntry;

public sealed class DeleteMonthEntryService(IMonthRepository monthRepository, IMonthEntryRepository entryRepository, EntryWriteAccess writeAccess) : IDeleteMonthEntryService
{
    public async Task<Result<Unit>> ExecuteAsync(MonthEntryKey request, CancellationToken cancellationToken)
    {
        var month = await monthRepository.GetAsync(request.Scope.HouseholdId, request.Scope.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<Unit>(MonthErrors.NotFound(request.Scope.MonthId));
        }

        var entry = await entryRepository.GetAsync(month.Id, request.Scope.Kind, request.EntryId, cancellationToken);
        if (entry is null)
        {
            return Result.Failure<Unit>(EntryErrors.NotFound(request.Scope.Kind, request.EntryId));
        }

        if (await writeAccess.CheckAsync(request.Scope.HouseholdId, entry.MemberId, cancellationToken) is { } forbidden)
        {
            return Result.Failure<Unit>(forbidden);
        }

        if (month.IsSettled)
        {
            return Result.Failure<Unit>(MonthErrors.Settled());
        }

        month.MarkEdited();
        entryRepository.Remove(entry);
        await entryRepository.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
