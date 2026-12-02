using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Entries;

namespace LifePuzzle.Application.Services.CreateMonthEntry;

public interface ICreateMonthEntryService : IService<CreateMonthEntryCommand, MonthEntryResponse>
{
}
