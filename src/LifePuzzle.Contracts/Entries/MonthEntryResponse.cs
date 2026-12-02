namespace LifePuzzle.Contracts.Entries;

public sealed record MonthEntryResponse(
    Guid Id,
    Guid MonthId,
    Guid MemberId,
    string Description,
    decimal Amount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
