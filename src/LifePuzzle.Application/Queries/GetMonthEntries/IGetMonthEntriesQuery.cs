using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Entries;

namespace LifePuzzle.Application.Queries.GetMonthEntries;

public interface IGetMonthEntriesQuery : IQuery<GetMonthEntriesRequest, PagedResponse<MonthEntryResponse>>
{
}
