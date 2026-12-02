using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Entries;

namespace LifePuzzle.Application.Queries.GetMonthEntries;

public sealed class GetMonthEntriesQuery(IMonthRepository monthRepository, IMonthEntryRepository entryRepository) : IGetMonthEntriesQuery
{
    public async Task<Result<PagedResponse<MonthEntryResponse>>> ExecuteAsync(GetMonthEntriesRequest request, CancellationToken cancellationToken)
    {
        var month = await monthRepository.GetAsync(request.Scope.HouseholdId, request.Scope.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<PagedResponse<MonthEntryResponse>>(MonthErrors.NotFound(request.Scope.MonthId));
        }

        var page = await entryRepository.GetPagedAsync(
            month.Id,
            request.Scope.Kind,
            request.Paging.SkipCount,
            request.Paging.NormalizedPageSize,
            cancellationToken);
        return page.ToPagedResponse(request.Paging, MonthEntryMapping.ToResponse);
    }
}
