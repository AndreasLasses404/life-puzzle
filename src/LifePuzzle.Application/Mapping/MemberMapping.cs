using LifePuzzle.Contracts.Members;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Mapping;

public static class MemberMapping
{
    public static MemberResponse ToResponse(this Member member) =>
        new(
            member.Id,
            member.HouseholdId,
            member.Name,
            member.Role.ToString(),
            member.Kind.ToString(),
            member.IsLinked,
            member.CreatedAtUtc,
            member.UpdatedAtUtc);
}
