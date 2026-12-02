using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.Application.Queries.GetMonthById;

public interface IGetMonthByIdQuery : IQuery<MonthKey, MonthDetailResponse>
{
}
