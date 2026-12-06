using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.CreateMember;
using LifePuzzle.Application.Services.UpdateMember;
using LifePuzzle.Contracts.Members;
using LifePuzzle.Domain.Members;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class MemberKindServiceTests
{
    private readonly Mock<IHouseholdRepository> _householdRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Guid _householdId = Guid.NewGuid();

    public MemberKindServiceTests()
    {
        _householdRepository.Setup(r => r.ExistsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    [Fact]
    public async Task Create_WithoutKind_IsAdult()
    {
        var result = await CreateService().ExecuteAsync(
            new CreateMemberCommand(_householdId, new CreateMemberRequest { Name = "Anna" }),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Adult", result.Value.Kind);
    }

    [Fact]
    public async Task Create_WithChildKind_IsChild()
    {
        Member? added = null;
        _memberRepository.Setup(r => r.Add(It.IsAny<Member>())).Callback<Member>(m => added = m);

        var result = await CreateService().ExecuteAsync(
            new CreateMemberCommand(_householdId, new CreateMemberRequest { Name = "Kid", Kind = "Child" }),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Child", result.Value.Kind);
        Assert.Equal(MemberKind.Child, added!.Kind);
    }

    [Fact]
    public async Task Update_WithChildKind_ChangesKind()
    {
        var member = SetupMember(MemberRole.Member);

        var result = await UpdateService().ExecuteAsync(Command(member, "Kid", "Child"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Child", result.Value.Kind);
        Assert.Equal(MemberKind.Child, member.Kind);
    }

    [Fact]
    public async Task Update_WithoutKind_KeepsCurrentKind()
    {
        var member = SetupMember(MemberRole.Member);
        member.SetKind(MemberKind.Child);

        var result = await UpdateService().ExecuteAsync(Command(member, "Kid B", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Kid B", member.Name);
        Assert.Equal("Child", result.Value.Kind);
    }

    [Fact]
    public async Task Update_BackToAdult_ChangesKind()
    {
        var member = SetupMember(MemberRole.Member);
        member.SetKind(MemberKind.Child);

        var result = await UpdateService().ExecuteAsync(Command(member, "Anna", "Adult"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MemberKind.Adult, member.Kind);
    }

    [Fact]
    public async Task Update_OwnerToChild_ReturnsIsOwnerAndChangesNothing()
    {
        var owner = SetupMember(MemberRole.Owner);

        var result = await UpdateService().ExecuteAsync(Command(owner, "New name", "Child"), CancellationToken.None);

        Assert.Equal("Member.IsOwner", result.Error!.Code);
        Assert.Equal(MemberKind.Adult, owner.Kind);
        Assert.Equal("Anna", owner.Name);
        _memberRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_OwnerToAdult_Succeeds()
    {
        var owner = SetupMember(MemberRole.Owner);

        var result = await UpdateService().ExecuteAsync(Command(owner, "Anna", "Adult"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Adult", result.Value.Kind);
    }

    private Member SetupMember(MemberRole role)
    {
        var member = role == MemberRole.Owner
            ? Member.CreateLinked(_householdId, "Anna", MemberRole.Owner, "uid", "anna@example.com")
            : Member.Create(_householdId, "Anna", role);
        _memberRepository
            .Setup(r => r.GetAsync(_householdId, member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(member);
        return member;
    }

    private UpdateMemberCommand Command(Member member, string name, string? kind) =>
        new(new MemberKey(_householdId, member.Id), new UpdateMemberRequest { Name = name, Kind = kind });

    private CreateMemberService CreateService() => new(_householdRepository.Object, _memberRepository.Object);

    private UpdateMemberService UpdateService() => new(_memberRepository.Object);
}
