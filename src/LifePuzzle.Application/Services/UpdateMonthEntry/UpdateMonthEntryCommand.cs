using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Entries;

namespace LifePuzzle.Application.Services.UpdateMonthEntry;

public sealed record UpdateMonthEntryCommand(MonthEntryKey Key, UpdateMonthEntryRequest Body);
