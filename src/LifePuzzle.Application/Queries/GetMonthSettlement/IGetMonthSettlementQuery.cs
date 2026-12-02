using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Settlements;

namespace LifePuzzle.Application.Queries.GetMonthSettlement;

public interface IGetMonthSettlementQuery : IQuery<MonthKey, SettlementResponse>
{
}
