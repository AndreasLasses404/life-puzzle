using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.Application.Services.CreateMonth;

public interface ICreateMonthService : IService<CreateMonthCommand, MonthResponse>
{
}
