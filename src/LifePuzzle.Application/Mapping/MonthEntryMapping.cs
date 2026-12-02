using LifePuzzle.Contracts.Entries;
using LifePuzzle.Domain.Entries;

namespace LifePuzzle.Application.Mapping;

public static class MonthEntryMapping
{
    public static MonthEntryResponse ToResponse(this MonthEntry entry) =>
        new(entry.Id, entry.MonthId, entry.MemberId, entry.Description, entry.Amount, entry.CreatedAtUtc, entry.UpdatedAtUtc);
}
