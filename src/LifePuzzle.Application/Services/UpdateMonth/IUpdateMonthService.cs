using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.Application.Services.UpdateMonth;

public interface IUpdateMonthService : IService<UpdateMonthCommand, MonthResponse>
{
}
