using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Members;
using Moq;

namespace LifePuzzle.UnitTests.Application.Common;

public class ScheduleEventWriteAccessTests
{
    private const string CallerUserId = "caller-uid";

    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly ScheduleEventWriteAccess _access;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _callerMemberId = Guid.NewGuid();

    public ScheduleEventWriteAccessTests()
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(u => u.UserId).Returns(CallerUserId);
        _access = new ScheduleEventWriteAccess(_memberRepository.Object, currentUser.Object);
    }

    [Theory]
    [InlineData(MemberRole.Member)]
    [InlineData(MemberRole.Owner)]
    public async Task CheckAsync_OwnEvent_IsAllowedAndReturnsTheCaller(MemberRole role)
    {
        CallerIs(role);

        var result = await _access.CheckAsync(_householdId, [_callerMemberId], CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(_callerMemberId, result.Value.MemberId);
    }

    [Fact]
    public async Task CheckAsync_WholeHouseholdEvent_IsAllowed()
    {
        CallerIs(MemberRole.Member);

        var result = await _access.CheckAsync(_householdId, [null], CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(MemberRole.Member, false)]
    [InlineData(MemberRole.Member, true)]
    [InlineData(MemberRole.Owner, false)]
    public async Task CheckAsync_ChildsEvent_IsAllowedForAnyMember(MemberRole role, bool childIsLinked)
    {
        CallerIs(role);
        var child = ExistingMember(MemberKind.Child, childIsLinked);

        var result = await _access.CheckAsync(_householdId, [child.Id], CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(MemberRole.Member, true)]
    [InlineData(MemberRole.Member, false)]
    [InlineData(MemberRole.Owner, true)]
    [InlineData(MemberRole.Owner, false)]
    public async Task CheckAsync_AnotherAdultsEvent_IsForbidden(MemberRole role, bool adultIsLinked)
    {
        CallerIs(role);
        var adult = ExistingMember(MemberKind.Adult, adultIsLinked);

        var result = await _access.CheckAsync(_householdId, [adult.Id], CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ScheduleEvent.NotYourEvent", result.Error!.Code);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    public async Task CheckAsync_AnyForbiddenMember_IsForbidden()
    {
        CallerIs(MemberRole.Member);
        var adult = ExistingMember(MemberKind.Adult, linked: true);

        var result = await _access.CheckAsync(_householdId, [_callerMemberId, adult.Id], CancellationToken.None);

        Assert.Equal("ScheduleEvent.NotYourEvent", result.Error!.Code);
    }

    [Fact]
    public async Task CheckAsync_UnknownMember_IsForbidden()
    {
        CallerIs(MemberRole.Owner);

        var result = await _access.CheckAsync(_householdId, [Guid.NewGuid()], CancellationToken.None);

        Assert.Equal("ScheduleEvent.NotYourEvent", result.Error!.Code);
    }

    [Fact]
    public async Task CheckAsync_CallerNotAMember_ReturnsHouseholdNotFound()
    {
        _memberRepository.Setup(r => r.GetMembershipAsync(_householdId, CallerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((HouseholdMembership?)null);

        var result = await _access.CheckAsync(_householdId, [null], CancellationToken.None);

        Assert.Equal("Household.NotFound", result.Error!.Code);
    }

    private void CallerIs(MemberRole role) =>
        _memberRepository.Setup(r => r.GetMembershipAsync(_householdId, CallerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdMembership(_callerMemberId, role));

    private Member ExistingMember(MemberKind kind, bool linked)
    {
        var member = linked
            ? Member.CreateLinked(_householdId, "Someone", MemberRole.Member, $"uid-{Guid.NewGuid():N}", "someone@example.com", kind)
            : Member.Create(_householdId, "Someone", MemberRole.Member, kind);
        _memberRepository.Setup(r => r.GetAsync(_householdId, member.Id, It.IsAny<CancellationToken>())).ReturnsAsync(member);
        return member;
    }
}
