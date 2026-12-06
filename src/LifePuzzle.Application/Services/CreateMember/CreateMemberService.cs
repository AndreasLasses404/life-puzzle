using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Members;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Services.CreateMember;

public sealed class CreateMemberService(IHouseholdRepository householdRepository, IMemberRepository memberRepository) : ICreateMemberService
{
    public async Task<Result<MemberResponse>> ExecuteAsync(CreateMemberCommand request, CancellationToken cancellationToken)
    {
        if (!await householdRepository.ExistsAsync(request.HouseholdId, cancellationToken))
        {
            return Result.Failure<MemberResponse>(HouseholdErrors.NotFound(request.HouseholdId));
        }

        var member = Member.Create(
            request.HouseholdId,
            request.Body.Name,
            kind: MemberKindParser.ParseOrDefault(request.Body.Kind, MemberKind.Adult));
        memberRepository.Add(member);
        await memberRepository.SaveChangesAsync(cancellationToken);
        return member.ToResponse();
    }
}
