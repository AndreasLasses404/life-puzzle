using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.Application.Queries.GetMonths;

public interface IGetMonthsQuery : IQuery<GetMonthsRequest, PagedResponse<MonthListItemResponse>>
{
}
