using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.AcceptInvitation;
using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Invitations;
using LifePuzzle.Domain.Members;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class AcceptInvitationServiceTests
{
    private readonly Mock<IInvitationRepository> _invitationRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<IHouseholdRepository> _householdRepository = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly AcceptInvitationService _service;
    private readonly Household _household = Household.Create("Home");

    public AcceptInvitationServiceTests()
    {
        _currentUser.SetupGet(u => u.UserId).Returns("wife-uid");
        _currentUser.SetupGet(u => u.Email).Returns("wife@example.com");
        _currentUser.SetupGet(u => u.EmailVerified).Returns(true);
        _currentUser.SetupGet(u => u.DisplayName).Returns("Wife");
        _householdRepository.Setup(r => r.GetByIdAsync(_household.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_household);
        _service = new AcceptInvitationService(
            _invitationRepository.Object,
            _memberRepository.Object,
            _householdRepository.Object,
            _currentUser.Object);
    }

    [Fact]
    public async Task ExecuteAsync_ForOtherEmail_ReturnsNotFound()
    {
        var invitation = SetupInvitation("someone@example.com", memberId: null);

        var result = await _service.ExecuteAsync(invitation.Id, CancellationToken.None);

        Assert.Equal("Invitation.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_EmailNotVerified_ReturnsForbidden()
    {
        _currentUser.SetupGet(u => u.EmailVerified).Returns(false);
        var invitation = SetupInvitation("wife@example.com", memberId: null);

        var result = await _service.ExecuteAsync(invitation.Id, CancellationToken.None);

        Assert.Equal("Invitation.EmailNotVerified", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_WithUnlinkedMemberId_LinksThatMember()
    {
        var member = Member.Create(_household.Id, "Wife");
        _memberRepository.Setup(r => r.GetAsync(_household.Id, member.Id, It.IsAny<CancellationToken>())).ReturnsAsync(member);
        var invitation = SetupInvitation("wife@example.com", member.Id);

        var result = await _service.ExecuteAsync(invitation.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("wife-uid", member.UserId);
        Assert.Equal(member.Id, result.Value.MemberId);
        _memberRepository.Verify(r => r.Add(It.IsAny<Member>()), Times.Never);
        _invitationRepository.Verify(r => r.Remove(invitation), Times.Once);
        _invitationRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WithMemberIdLinkedMeanwhile_CreatesNewMember()
    {
        var takenMember = Member.CreateLinked(_household.Id, "Someone", MemberRole.Member, "other-uid", "o@example.com");
        _memberRepository.Setup(r => r.GetAsync(_household.Id, takenMember.Id, It.IsAny<CancellationToken>())).ReturnsAsync(takenMember);
        var invitation = SetupInvitation("wife@example.com", takenMember.Id);
        Member? added = null;
        _memberRepository.Setup(r => r.Add(It.IsAny<Member>())).Callback<Member>(m => added = m);

        var result = await _service.ExecuteAsync(invitation.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("other-uid", takenMember.UserId);
        Assert.Equal("wife-uid", added!.UserId);
        Assert.Equal(MemberRole.Member, added.Role);
        Assert.Equal("Wife", added.Name);
        Assert.Equal(added.Id, result.Value.MemberId);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutMemberId_JoinsAsAdult()
    {
        var invitation = SetupInvitation("wife@example.com", memberId: null);
        Member? added = null;
        _memberRepository.Setup(r => r.Add(It.IsAny<Member>())).Callback<Member>(m => added = m);

        var result = await _service.ExecuteAsync(invitation.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MemberKind.Adult, added!.Kind);
    }

    [Fact]
    public async Task ExecuteAsync_LinkingExistingChildMember_KeepsChild()
    {
        var child = Member.Create(_household.Id, "Kid", MemberRole.Member, MemberKind.Child);
        _memberRepository.Setup(r => r.GetAsync(_household.Id, child.Id, It.IsAny<CancellationToken>())).ReturnsAsync(child);
        var invitation = SetupInvitation("wife@example.com", child.Id);

        var result = await _service.ExecuteAsync(invitation.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("wife-uid", child.UserId);
        Assert.Equal(MemberKind.Child, child.Kind);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsHouseholdCurrency()
    {
        _household.ChangeCurrency("EUR");
        var invitation = SetupInvitation("wife@example.com", memberId: null);

        var result = await _service.ExecuteAsync(invitation.Id, CancellationToken.None);

        Assert.Equal("EUR", result.Value.Currency);
    }

    [Fact]
    public async Task ExecuteAsync_CallerAlreadyMember_RemovesInvitationOnly()
    {
        var existing = Member.CreateLinked(_household.Id, "Wife", MemberRole.Member, "wife-uid", "wife@example.com");
        _memberRepository.Setup(r => r.GetByUserAsync(_household.Id, "wife-uid", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var invitation = SetupInvitation("wife@example.com", memberId: null);

        var result = await _service.ExecuteAsync(invitation.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Member", result.Value.Role);
        Assert.Equal(existing.Id, result.Value.MemberId);
        _memberRepository.Verify(r => r.Add(It.IsAny<Member>()), Times.Never);
        _invitationRepository.Verify(r => r.Remove(invitation), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ConcurrentAcceptanceAlreadyJoined_ReturnsHousehold()
    {
        var invitation = SetupInvitation("wife@example.com", memberId: null);
        var joinedMemberId = Guid.NewGuid();
        _invitationRepository
            .Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("conflict", new Exception()));
        _memberRepository
            .Setup(r => r.GetMembershipAsync(_household.Id, "wife-uid", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdMembership(joinedMemberId, MemberRole.Member));

        var result = await _service.ExecuteAsync(invitation.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(_household.Id, result.Value.Id);
        Assert.Equal("Member", result.Value.Role);
        Assert.Equal(joinedMemberId, result.Value.MemberId);
    }

    [Fact]
    public async Task ExecuteAsync_ConflictWithoutMembership_Rethrows()
    {
        var invitation = SetupInvitation("wife@example.com", memberId: null);
        _invitationRepository
            .Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("conflict", new Exception()));

        await Assert.ThrowsAsync<PersistenceConflictException>(() => _service.ExecuteAsync(invitation.Id, CancellationToken.None));
    }

    private Invitation SetupInvitation(string email, Guid? memberId)
    {
        var invitation = Invitation.Create(_household.Id, email, memberId, "owner-uid");
        _invitationRepository.Setup(r => r.GetByIdAsync(invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(invitation);
        return invitation;
    }
}
