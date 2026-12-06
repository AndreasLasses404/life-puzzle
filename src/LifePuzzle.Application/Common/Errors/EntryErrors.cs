using LifePuzzle.Domain.Entries;

namespace LifePuzzle.Application.Common.Errors;

public static class EntryErrors
{
    public static Error NotFound(EntryKind kind, Guid entryId) =>
        Error.NotFound($"{kind}.NotFound", $"No {kind.ToString().ToLowerInvariant()} was found with id '{entryId}'.");

    public static Error NotYourEntry(Guid memberId) =>
        Error.Forbidden(
            "Entry.NotYourEntry",
            $"You can only change your own incomes and expenses, or the owner those of unlinked members; member '{memberId}' is neither.");

    public static Error MemberNotParticipant(Guid memberId) =>
        Error.Validation("Entry.MemberNotParticipant", $"Member '{memberId}' is not a participant of this month.");
}
