using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.Application.Services.SetMonthStatus;

public interface ISetMonthStatusService : IService<SetMonthStatusCommand, MonthResponse>
{
}
