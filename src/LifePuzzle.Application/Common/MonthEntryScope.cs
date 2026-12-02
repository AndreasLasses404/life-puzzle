using LifePuzzle.Domain.Entries;

namespace LifePuzzle.Application.Common;

/// <summary>Identifies an entry collection: the incomes or the expenses of one month in one household.</summary>
public sealed record MonthEntryScope(Guid HouseholdId, Guid MonthId, EntryKind Kind);

public sealed record MonthEntryKey(MonthEntryScope Scope, Guid EntryId);
