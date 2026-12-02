using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Entries;

namespace LifePuzzle.Application.Queries.GetMonthEntryById;

public interface IGetMonthEntryByIdQuery : IQuery<MonthEntryKey, MonthEntryResponse>
{
}
