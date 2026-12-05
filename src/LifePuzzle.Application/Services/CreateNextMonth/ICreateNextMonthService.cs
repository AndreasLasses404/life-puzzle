using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.Application.Services.CreateNextMonth;

public interface ICreateNextMonthService : IService<CreateNextMonthCommand, MonthResponse>
{
}
