using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Entries;

namespace LifePuzzle.Application.Services.UpdateMonthEntry;

public interface IUpdateMonthEntryService : IService<UpdateMonthEntryCommand, MonthEntryResponse>
{
}
