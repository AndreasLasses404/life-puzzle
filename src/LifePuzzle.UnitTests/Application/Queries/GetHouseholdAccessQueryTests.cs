using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetHouseholdAccess;
using LifePuzzle.Application.Queries.GetHouseholdMembership;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Members;
using Moq;

namespace LifePuzzle.UnitTests.Application.Queries;

public class GetHouseholdAccessQueryTests
{
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly GetHouseholdAccessQuery _query;
    private readonly Guid _householdId = Guid.NewGuid();

    public GetHouseholdAccessQueryTests()
    {
        _currentUser.SetupGet(u => u.UserId).Returns("uid");
        _query = new GetHouseholdAccessQuery(new GetHouseholdMembershipQuery(_memberRepository.Object), _currentUser.Object);
    }

    [Fact]
    public async Task ExecuteAsync_NotMember_ReturnsNotFound()
    {
        var result = await _query.ExecuteAsync(new HouseholdAccessRequest(_householdId, OwnerRequired: false), CancellationToken.None);

        Assert.Equal("Household.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_MemberWhenOwnerRequired_ReturnsOwnerRequired()
    {
        SetupRole(MemberRole.Member);

        var result = await _query.ExecuteAsync(new HouseholdAccessRequest(_householdId, OwnerRequired: true), CancellationToken.None);

        Assert.Equal("Household.OwnerRequired", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_MemberWhenOwnerNotRequired_ReturnsMember()
    {
        SetupRole(MemberRole.Member);

        var result = await _query.ExecuteAsync(new HouseholdAccessRequest(_householdId, OwnerRequired: false), CancellationToken.None);

        Assert.Equal(MemberRole.Member, result.Value);
    }

    [Fact]
    public async Task ExecuteAsync_OwnerWhenOwnerRequired_ReturnsOwner()
    {
        SetupRole(MemberRole.Owner);

        var result = await _query.ExecuteAsync(new HouseholdAccessRequest(_householdId, OwnerRequired: true), CancellationToken.None);

        Assert.Equal(MemberRole.Owner, result.Value);
    }

    private void SetupRole(MemberRole role) =>
        _memberRepository
            .Setup(r => r.GetMembershipAsync(_householdId, "uid", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdMembership(Guid.NewGuid(), role));
}
