using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.UnlinkMember;
using LifePuzzle.Domain.Members;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class UnlinkMemberServiceTests
{
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly UnlinkMemberService _service;

    public UnlinkMemberServiceTests()
    {
        _service = new UnlinkMemberService(_memberRepository.Object);
    }

    [Fact]
    public async Task ExecuteAsync_Owner_ReturnsIsOwner()
    {
        var owner = Setup(Member.CreateLinked(Guid.NewGuid(), "Owner", MemberRole.Owner, "uid", "o@example.com"));

        var result = await _service.ExecuteAsync(new MemberKey(owner.HouseholdId, owner.Id), CancellationToken.None);

        Assert.Equal("Member.IsOwner", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_NotLinked_ReturnsNotLinked()
    {
        var member = Setup(Member.Create(Guid.NewGuid(), "Child"));

        var result = await _service.ExecuteAsync(new MemberKey(member.HouseholdId, member.Id), CancellationToken.None);

        Assert.Equal("Member.NotLinked", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_MemberMissing_ReturnsNotFound()
    {
        var result = await _service.ExecuteAsync(new MemberKey(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("Member.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_Linked_UnlinksAndSaves()
    {
        var member = Setup(Member.CreateLinked(Guid.NewGuid(), "Wife", MemberRole.Member, "wife-uid", "w@example.com"));

        var result = await _service.ExecuteAsync(new MemberKey(member.HouseholdId, member.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(member.IsLinked);
        _memberRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private Member Setup(Member member)
    {
        _memberRepository
            .Setup(r => r.GetAsync(member.HouseholdId, member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(member);
        return member;
    }
}
