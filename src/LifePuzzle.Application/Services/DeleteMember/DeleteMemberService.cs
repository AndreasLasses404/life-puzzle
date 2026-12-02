using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;

namespace LifePuzzle.Application.Services.DeleteMember;

public sealed class DeleteMemberService(IMemberRepository memberRepository) : IDeleteMemberService
{
    public async Task<Result<Unit>> ExecuteAsync(MemberKey request, CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetAsync(request.HouseholdId, request.MemberId, cancellationToken);
        if (member is null)
        {
            return Result.Failure<Unit>(MemberErrors.NotFound(request.MemberId));
        }

        if (await memberRepository.IsParticipantInAnyMonthAsync(member.Id, cancellationToken))
        {
            return Result.Failure<Unit>(MemberErrors.InUse(member.Id));
        }

        memberRepository.Remove(member);
        await memberRepository.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
