namespace LifePuzzle.Application.Common.Errors;

public static class MonthErrors
{
    public static Error NotFound(Guid monthId) =>
        Error.NotFound("Month.NotFound", $"No month was found with id '{monthId}'.");

    public static Error AlreadyExists(int year, int month) =>
        Error.Conflict("Month.AlreadyExists", $"The household already has a month {year}-{month:D2}.");

    public static Error InvalidParticipants(string reason) =>
        Error.Validation("Month.InvalidParticipants", reason);

    public static Error ParticipantHasEntries(IEnumerable<Guid> memberIds) =>
        Error.Conflict(
            "Month.ParticipantHasEntries",
            $"Participants with incomes or expenses in this month cannot be removed: {string.Join(", ", memberIds)}.");
}
