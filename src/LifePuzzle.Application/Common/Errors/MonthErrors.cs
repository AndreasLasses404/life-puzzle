using LifePuzzle.Domain.Months;

namespace LifePuzzle.Application.Common.Errors;

public static class MonthErrors
{
    public static Error NotFound(Guid monthId) =>
        Error.NotFound("Month.NotFound", $"No month was found with id '{monthId}'.");

    public static Error AlreadyExists(int year, int month) =>
        Error.Conflict("Month.AlreadyExists", $"The household already has a month {year}-{month:D2}.");

    public static Error Settled() =>
        Error.Conflict("Month.Settled", "The month is settled and locked. Reopen it to change it.");

    public static Error NoPreviousMonth() =>
        Error.Conflict("Month.NoPreviousMonth", "The household has no month to copy yet.");

    public static Error NextMonthOutOfRange(int year, int month) =>
        Error.Validation("Month.NextMonthOutOfRange", $"The next month {year}-{month:D2} is after {Month.MaxYear}-12.");

    public static Error InvalidStatus(string status) =>
        Error.Validation("Month.InvalidStatus", $"A month's status can only be set to Open or Settled, not '{status}'.");

    public static Error InvalidParticipants(string reason) =>
        Error.Validation("Month.InvalidParticipants", reason);

    public static Error ParticipantHasEntries(IEnumerable<Guid> memberIds) =>
        Error.Conflict(
            "Month.ParticipantHasEntries",
            $"Participants with incomes or expenses in this month cannot be removed: {string.Join(", ", memberIds)}.");
}
