using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Entries;

namespace LifePuzzle.Application.Queries.GetMonthEntryById;

public sealed class GetMonthEntryByIdQuery(IMonthRepository monthRepository, IMonthEntryRepository entryRepository) : IGetMonthEntryByIdQuery
{
    public async Task<Result<MonthEntryResponse>> ExecuteAsync(MonthEntryKey request, CancellationToken cancellationToken)
    {
        var month = await monthRepository.GetAsync(request.Scope.HouseholdId, request.Scope.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<MonthEntryResponse>(MonthErrors.NotFound(request.Scope.MonthId));
        }

        var entry = await entryRepository.GetAsync(month.Id, request.Scope.Kind, request.EntryId, cancellationToken);
        if (entry is null)
        {
            return Result.Failure<MonthEntryResponse>(EntryErrors.NotFound(request.Scope.Kind, request.EntryId));
        }

        return entry.ToResponse();
    }
}
