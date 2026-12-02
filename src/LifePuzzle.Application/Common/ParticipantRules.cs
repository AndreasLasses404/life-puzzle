using LifePuzzle.Application.Common.Errors;

namespace LifePuzzle.Application.Common;

/// <summary>
/// The rule shared by creating and updating a month: participants must be a non-empty set of the household's members.
/// </summary>
public static class ParticipantRules
{
    public static Error? Validate(IReadOnlyCollection<Guid> participantIds, IReadOnlyCollection<Guid> householdMemberIds)
    {
        if (participantIds.Count == 0)
        {
            return MonthErrors.InvalidParticipants("A month must have at least one participant, and the household must have members.");
        }

        var foreign = participantIds.Except(householdMemberIds).ToList();
        return foreign.Count == 0
            ? null
            : MonthErrors.InvalidParticipants($"These ids are not members of the household: {string.Join(", ", foreign)}.");
    }
}
