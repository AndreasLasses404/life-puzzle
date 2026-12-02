using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.Application.Queries.GetMembers;

public sealed class GetMembersQuery(IHouseholdRepository householdRepository, IMemberRepository memberRepository) : IGetMembersQuery
{
    public async Task<Result<PagedResponse<MemberResponse>>> ExecuteAsync(GetMembersRequest request, CancellationToken cancellationToken)
    {
        if (!await householdRepository.ExistsAsync(request.HouseholdId, cancellationToken))
        {
            return Result.Failure<PagedResponse<MemberResponse>>(HouseholdErrors.NotFound(request.HouseholdId));
        }

        var page = await memberRepository.GetPagedAsync(
            request.HouseholdId,
            request.Paging.SkipCount,
            request.Paging.NormalizedPageSize,
            cancellationToken);
        return page.ToPagedResponse(request.Paging, MemberMapping.ToResponse);
    }
}
