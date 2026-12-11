namespace LifePuzzle.Application.Common.Errors;

public static class ScheduleEventErrors
{
    public static Error NotFound(Guid scheduleEventId) =>
        Error.NotFound("ScheduleEvent.NotFound", $"No schedule event was found with id '{scheduleEventId}'.");

    public static Error Invalid(string reason) =>
        Error.Validation("ScheduleEvent.Invalid", reason);

    public static Error InvalidMember(Guid memberId) =>
        Error.Validation("ScheduleEvent.InvalidMember", $"The id '{memberId}' is not a member of the household.");

    public static Error NotYourEvent(Guid memberId) =>
        Error.Forbidden(
            "ScheduleEvent.NotYourEvent",
            $"You can only change your own events, the whole household's or a child's; member '{memberId}' is none of these.");

    public static Error InvalidRange(string reason) =>
        Error.Validation("ScheduleEvent.InvalidRange", reason);
}
