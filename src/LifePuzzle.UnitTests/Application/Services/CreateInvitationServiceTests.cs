using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.CreateInvitation;
using LifePuzzle.Contracts.Invitations;
using LifePuzzle.Domain.Invitations;
using LifePuzzle.Domain.Members;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class CreateInvitationServiceTests
{
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<IInvitationRepository> _invitationRepository = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly CreateInvitationService _service;
    private readonly Guid _householdId = Guid.NewGuid();

    public CreateInvitationServiceTests()
    {
        _currentUser.SetupGet(u => u.UserId).Returns("owner-uid");
        _service = new CreateInvitationService(_memberRepository.Object, _invitationRepository.Object, _currentUser.Object);
    }

    [Fact]
    public async Task ExecuteAsync_MemberIdAlreadyLinked_ReturnsInvalidMember()
    {
        var linked = Member.CreateLinked(_householdId, "Wife", MemberRole.Member, "wife-uid", "w@example.com");
        _memberRepository.Setup(r => r.GetAsync(_householdId, linked.Id, It.IsAny<CancellationToken>())).ReturnsAsync(linked);

        var result = await _service.ExecuteAsync(Command("new@example.com", linked.Id), CancellationToken.None);

        Assert.Equal("Invitation.InvalidMember", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_MemberIdNotInHousehold_ReturnsInvalidMember()
    {
        var result = await _service.ExecuteAsync(Command("new@example.com", Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("Invitation.InvalidMember", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_EmailAlreadyMember_ReturnsAlreadyMember()
    {
        _memberRepository
            .Setup(r => r.IsLinkedToEmailAsync(_householdId, "firstlast@gmail.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _service.ExecuteAsync(Command("First.Last@gmail.com", null), CancellationToken.None);

        Assert.Equal("Invitation.AlreadyMember", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_PendingExists_ReturnsAlreadyExists()
    {
        _invitationRepository
            .Setup(r => r.ExistsAsync(_householdId, "new@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _service.ExecuteAsync(Command("New@Example.com", null), CancellationToken.None);

        Assert.Equal("Invitation.AlreadyExists", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_Valid_AddsInvitation()
    {
        Invitation? added = null;
        _invitationRepository.Setup(r => r.Add(It.IsAny<Invitation>())).Callback<Invitation>(i => added = i);

        var result = await _service.ExecuteAsync(Command("new@example.com", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(_householdId, added!.HouseholdId);
        Assert.Equal("owner-uid", added.InvitedByUserId);
        _invitationRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ConcurrentDuplicate_ReturnsAlreadyExists()
    {
        _invitationRepository
            .Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("duplicate", new Exception()));

        var result = await _service.ExecuteAsync(Command("new@example.com", null), CancellationToken.None);

        Assert.Equal("Invitation.AlreadyExists", result.Error!.Code);
    }

    private CreateInvitationCommand Command(string email, Guid? memberId) =>
        new(_householdId, new CreateInvitationRequest { Email = email, MemberId = memberId });
}
