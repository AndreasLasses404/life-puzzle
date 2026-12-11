using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Settlements;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.Application.Queries.GetMonths;

public sealed class GetMonthsQuery(
    IHouseholdRepository householdRepository,
    IMonthRepository monthRepository,
    IMonthSettlementLoader settlementLoader) : IGetMonthsQuery
{
    public async Task<Result<PagedResponse<MonthListItemResponse>>> ExecuteAsync(GetMonthsRequest request, CancellationToken cancellationToken)
    {
        if (!await householdRepository.ExistsAsync(request.HouseholdId, cancellationToken))
        {
            return Result.Failure<PagedResponse<MonthListItemResponse>>(HouseholdErrors.NotFound(request.HouseholdId));
        }

        var page = await monthRepository.GetPagedAsync(
            request.HouseholdId,
            request.Paging.SkipCount,
            request.Paging.NormalizedPageSize,
            cancellationToken);
        var settlements = await settlementLoader.LoadManyAsync(page.Items, cancellationToken);
        return page.ToPagedResponse(request.Paging, month => month.ToListItemResponse(settlements[month.Id]));
    }
}
