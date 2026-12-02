using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.Application.Services.UpdateMonth;

public sealed record UpdateMonthCommand(MonthKey Key, UpdateMonthRequest Body);
