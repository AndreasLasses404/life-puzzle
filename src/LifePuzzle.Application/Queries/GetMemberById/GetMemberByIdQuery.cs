using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.Application.Queries.GetMemberById;

public sealed class GetMemberByIdQuery(IMemberRepository memberRepository) : IGetMemberByIdQuery
{
    public async Task<Result<MemberResponse>> ExecuteAsync(MemberKey request, CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetAsync(request.HouseholdId, request.MemberId, cancellationToken);
        return member is null
            ? Result.Failure<MemberResponse>(MemberErrors.NotFound(request.MemberId))
            : member.ToResponse();
    }
}
