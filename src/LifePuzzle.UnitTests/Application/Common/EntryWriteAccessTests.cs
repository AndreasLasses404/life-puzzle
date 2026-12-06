using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Members;
using Moq;

namespace LifePuzzle.UnitTests.Application.Common;

public class EntryWriteAccessTests
{
    private const string CallerUserId = "caller-uid";

    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly EntryWriteAccess _access;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _callerMemberId = Guid.NewGuid();

    public EntryWriteAccessTests()
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(u => u.UserId).Returns(CallerUserId);
        _access = new EntryWriteAccess(_memberRepository.Object, currentUser.Object);
    }

    [Theory]
    [InlineData(MemberRole.Member)]
    [InlineData(MemberRole.Owner)]
    public async Task CheckAsync_OwnMember_IsAllowed(MemberRole role)
    {
        CallerIs(role);

        var error = await _access.CheckAsync(_householdId, _callerMemberId, CancellationToken.None);

        Assert.Null(error);
    }

    [Fact]
    public async Task CheckAsync_OwnerForUnlinkedMember_IsAllowed()
    {
        CallerIs(MemberRole.Owner);
        var child = ExistingMember(linked: false);

        var error = await _access.CheckAsync(_householdId, child.Id, CancellationToken.None);

        Assert.Null(error);
    }

    [Fact]
    public async Task CheckAsync_OwnerForOtherLinkedMember_IsForbidden()
    {
        CallerIs(MemberRole.Owner);
        var other = ExistingMember(linked: true);

        var error = await _access.CheckAsync(_householdId, other.Id, CancellationToken.None);

        Assert.Equal("Entry.NotYourEntry", error!.Code);
        Assert.Equal(ErrorType.Forbidden, error.Type);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CheckAsync_PlainMemberForSomeoneElse_IsForbidden(bool otherIsLinked)
    {
        CallerIs(MemberRole.Member);
        var other = ExistingMember(otherIsLinked);

        var error = await _access.CheckAsync(_householdId, other.Id, CancellationToken.None);

        Assert.Equal("Entry.NotYourEntry", error!.Code);
    }

    [Fact]
    public async Task CheckAsync_OwnerForUnknownMember_IsForbidden()
    {
        CallerIs(MemberRole.Owner);

        var error = await _access.CheckAsync(_householdId, Guid.NewGuid(), CancellationToken.None);

        Assert.Equal("Entry.NotYourEntry", error!.Code);
    }

    [Fact]
    public async Task CheckAsync_CallerNotAMember_ReturnsHouseholdNotFound()
    {
        _memberRepository.Setup(r => r.GetMembershipAsync(_householdId, CallerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((HouseholdMembership?)null);

        var error = await _access.CheckAsync(_householdId, Guid.NewGuid(), CancellationToken.None);

        Assert.Equal("Household.NotFound", error!.Code);
    }

    private void CallerIs(MemberRole role) =>
        _memberRepository.Setup(r => r.GetMembershipAsync(_householdId, CallerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdMembership(_callerMemberId, role));

    private Member ExistingMember(bool linked)
    {
        var member = linked
            ? Member.CreateLinked(_householdId, "Someone", MemberRole.Member, $"uid-{Guid.NewGuid():N}", "someone@example.com")
            : Member.Create(_householdId, "Someone");
        _memberRepository.Setup(r => r.GetAsync(_householdId, member.Id, It.IsAny<CancellationToken>())).ReturnsAsync(member);
        return member;
    }
}
