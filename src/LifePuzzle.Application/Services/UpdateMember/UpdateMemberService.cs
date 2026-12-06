using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Members;
using LifePuzzle.Domain.Members;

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

        var kind = MemberKindParser.ParseOrDefault(request.Body.Kind, member.Kind);
        if (kind == MemberKind.Child && member.Role == MemberRole.Owner)
        {
            return Result.Failure<MemberResponse>(MemberErrors.IsOwner(member.Id));
        }

        member.Rename(request.Body.Name);
        member.SetKind(kind);
        await memberRepository.SaveChangesAsync(cancellationToken);
        return member.ToResponse();
    }
}
