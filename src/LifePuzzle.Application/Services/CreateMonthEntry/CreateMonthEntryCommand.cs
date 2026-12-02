using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Entries;

namespace LifePuzzle.Application.Services.CreateMonthEntry;

public sealed record CreateMonthEntryCommand(MonthEntryScope Scope, CreateMonthEntryRequest Body);
