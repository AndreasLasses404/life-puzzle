using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Settlements;
using LifePuzzle.Contracts.Settlements;

namespace LifePuzzle.Application.Queries.GetMonthSettlement;

public sealed class GetMonthSettlementQuery(IMonthRepository monthRepository, IMonthSettlementLoader settlementLoader)
    : IGetMonthSettlementQuery
{
    public async Task<Result<SettlementResponse>> ExecuteAsync(MonthKey request, CancellationToken cancellationToken)
    {
        var month = await monthRepository.GetAsync(request.HouseholdId, request.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<SettlementResponse>(MonthErrors.NotFound(request.MonthId));
        }

        var loaded = await settlementLoader.LoadAsync(month, cancellationToken);
        return loaded.Settlement;
    }
}
