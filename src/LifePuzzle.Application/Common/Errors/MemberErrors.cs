namespace LifePuzzle.Application.Common.Errors;

public static class MemberErrors
{
    public static Error NotFound(Guid memberId) =>
        Error.NotFound("Member.NotFound", $"No member was found with id '{memberId}'.");

    public static Error InUse(Guid memberId) =>
        Error.Conflict("Member.InUse", $"Member '{memberId}' participates in at least one month and cannot be deleted.");
}
