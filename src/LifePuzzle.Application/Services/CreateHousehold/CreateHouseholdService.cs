using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Services.CreateHousehold;

public sealed class CreateHouseholdService(
    IHouseholdRepository householdRepository,
    IMemberRepository memberRepository,
    ICurrentUser currentUser,
    HouseholdOptions options) : ICreateHouseholdService
{
    public async Task<Result<HouseholdResponse>> ExecuteAsync(CreateHouseholdRequest request, CancellationToken cancellationToken)
    {
        // The allowlist trusts the email, so it must be one the identity provider has verified.
        if (!currentUser.EmailVerified || !options.CreatorEmails.Select(EmailAddress.Normalize).Contains(currentUser.Email))
        {
            return Result.Failure<HouseholdResponse>(HouseholdErrors.CreationNotAllowed());
        }

        var household = Household.Create(request.Name, request.Currency);
        householdRepository.Add(household);
        var owner = Member.CreateLinked(
            household.Id,
            currentUser.DisplayName,
            MemberRole.Owner,
            currentUser.UserId,
            currentUser.Email);
        memberRepository.Add(owner);

        // Both repositories share the request's unit of work, so this saves the household and its owner together.
        await householdRepository.SaveChangesAsync(cancellationToken);
        return household.ToResponse(new HouseholdMembership(owner.Id, owner.Role));
    }
}
