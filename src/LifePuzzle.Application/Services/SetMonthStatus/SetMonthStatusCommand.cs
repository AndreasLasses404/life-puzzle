using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.Application.Services.SetMonthStatus;

public sealed record SetMonthStatusCommand(MonthKey Key, SetMonthStatusRequest Body);
