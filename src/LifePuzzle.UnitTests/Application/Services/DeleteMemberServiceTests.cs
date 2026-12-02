using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.DeleteMember;
using LifePuzzle.Domain.Members;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class DeleteMemberServiceTests
{
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly DeleteMemberService _service;
    private readonly Member _member = Member.Create(Guid.NewGuid(), "Anna");

    public DeleteMemberServiceTests()
    {
        _service = new DeleteMemberService(_memberRepository.Object);
        _memberRepository
            .Setup(r => r.GetAsync(_member.HouseholdId, _member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_member);
    }

    [Fact]
    public async Task ExecuteAsync_WhenMemberParticipatesInAMonth_ReturnsConflict()
    {
        _memberRepository
            .Setup(r => r.IsParticipantInAnyMonthAsync(_member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _service.ExecuteAsync(new MemberKey(_member.HouseholdId, _member.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Member.InUse", result.Error!.Code);
        _memberRepository.Verify(r => r.Remove(It.IsAny<Member>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_Owner_ReturnsIsOwner()
    {
        var owner = Member.CreateLinked(Guid.NewGuid(), "Owner", MemberRole.Owner, "uid", "o@example.com");
        _memberRepository
            .Setup(r => r.GetAsync(owner.HouseholdId, owner.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(owner);

        var result = await _service.ExecuteAsync(new MemberKey(owner.HouseholdId, owner.Id), CancellationToken.None);

        Assert.Equal("Member.IsOwner", result.Error!.Code);
        _memberRepository.Verify(r => r.Remove(It.IsAny<Member>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenMemberMissing_ReturnsNotFound()
    {
        var result = await _service.ExecuteAsync(new MemberKey(_member.HouseholdId, Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Member.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_WhenFree_RemovesAndSaves()
    {
        var result = await _service.ExecuteAsync(new MemberKey(_member.HouseholdId, _member.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _memberRepository.Verify(r => r.Remove(_member), Times.Once);
        _memberRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
