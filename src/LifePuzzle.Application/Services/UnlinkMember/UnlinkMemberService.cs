using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Services.UnlinkMember;

public sealed class UnlinkMemberService(IMemberRepository memberRepository) : IUnlinkMemberService
{
    public async Task<Result<Unit>> ExecuteAsync(MemberKey request, CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetAsync(request.HouseholdId, request.MemberId, cancellationToken);
        if (member is null)
        {
            return Result.Failure<Unit>(MemberErrors.NotFound(request.MemberId));
        }

        if (member.Role == MemberRole.Owner)
        {
            return Result.Failure<Unit>(MemberErrors.IsOwner(member.Id));
        }

        if (!member.IsLinked)
        {
            return Result.Failure<Unit>(MemberErrors.NotLinked(member.Id));
        }

        member.UnlinkUser();
        await memberRepository.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
