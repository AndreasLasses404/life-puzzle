using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Settlements;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Domain.Entries;

namespace LifePuzzle.Application.Queries.GetMonthById;

public sealed class GetMonthByIdQuery(IMonthRepository monthRepository, IMonthSettlementLoader settlementLoader)
    : IGetMonthByIdQuery
{
    public async Task<Result<MonthDetailResponse>> ExecuteAsync(MonthKey request, CancellationToken cancellationToken)
    {
        var month = await monthRepository.GetAsync(request.HouseholdId, request.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<MonthDetailResponse>(MonthErrors.NotFound(request.MonthId));
        }

        var loaded = await settlementLoader.LoadAsync(month, cancellationToken);

        return month.ToDetailResponse(
            EntriesOfKind(loaded.Entries, EntryKind.Income),
            EntriesOfKind(loaded.Entries, EntryKind.Expense),
            loaded.Settlement);
    }

    private static List<MonthEntryResponse> EntriesOfKind(IReadOnlyList<MonthEntry> entries, EntryKind kind) =>
        entries.Where(e => e.Kind == kind).Select(MonthEntryMapping.ToResponse).ToList();
}
