using LifePuzzle.Application.Common;

namespace LifePuzzle.Application.Queries.GetMonthEntries;

public sealed record GetMonthEntriesRequest(MonthEntryScope Scope, PagedRequest Paging);
