using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.Application.Services.UpdateMember;

public sealed class UpdateMemberService(IMemberRepository memberRepository) : IUpdateMemberService
{
    public async Task<Result<MemberResponse>> ExecuteAsync(UpdateMemberCommand request, CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetAsync(request.Key.HouseholdId, request.Key.MemberId, cancellationToken);
        if (member is null)
        {
            return Result.Failure<MemberResponse>(MemberErrors.NotFound(request.Key.MemberId));
        }

        member.Rename(request.Body.Name);
        await memberRepository.SaveChangesAsync(cancellationToken);
        return member.ToResponse();
    }
}
