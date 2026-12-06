using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.CreateHousehold;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Members;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class CreateHouseholdServiceTests
{
    private readonly Mock<IHouseholdRepository> _householdRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<ICurrentUser> _currentUser = new();

    public CreateHouseholdServiceTests()
    {
        _currentUser.SetupGet(u => u.UserId).Returns("owner-uid");
        _currentUser.SetupGet(u => u.Email).Returns("owner@example.com");
        _currentUser.SetupGet(u => u.DisplayName).Returns("Owner");
        _currentUser.SetupGet(u => u.EmailVerified).Returns(true);
    }

    [Fact]
    public async Task ExecuteAsync_CallerNotOnAllowlist_ReturnsCreationNotAllowed()
    {
        var service = CreateService("someone.else@example.com");

        var result = await service.ExecuteAsync(new CreateHouseholdRequest { Name = "Home" }, CancellationToken.None);

        Assert.Equal("Household.CreationNotAllowed", result.Error!.Code);
        _householdRepository.Verify(r => r.Add(It.IsAny<Household>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_AllowlistedEmailNotVerified_ReturnsCreationNotAllowed()
    {
        _currentUser.SetupGet(u => u.EmailVerified).Returns(false);
        var service = CreateService("owner@example.com");

        var result = await service.ExecuteAsync(new CreateHouseholdRequest { Name = "Home" }, CancellationToken.None);

        Assert.Equal("Household.CreationNotAllowed", result.Error!.Code);
        _householdRepository.Verify(r => r.Add(It.IsAny<Household>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_CallerOnAllowlistInOtherCase_CreatesHouseholdWithLinkedOwner()
    {
        Member? owner = null;
        _memberRepository.Setup(r => r.Add(It.IsAny<Member>())).Callback<Member>(m => owner = m);
        var service = CreateService("Owner@Example.com");

        var result = await service.ExecuteAsync(new CreateHouseholdRequest { Name = "Home" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Owner", result.Value.Role);
        Assert.NotNull(owner);
        Assert.Equal(MemberRole.Owner, owner.Role);
        Assert.Equal("owner-uid", owner.UserId);
        Assert.Equal("Owner", owner.Name);
        Assert.Equal(result.Value.Id, owner.HouseholdId);
        Assert.Equal(owner.Id, result.Value.MemberId);
        _householdRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutCurrency_DefaultsToSek()
    {
        Household? added = null;
        _householdRepository.Setup(r => r.Add(It.IsAny<Household>())).Callback<Household>(h => added = h);
        var service = CreateService("owner@example.com");

        var result = await service.ExecuteAsync(new CreateHouseholdRequest { Name = "Home" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("SEK", result.Value.Currency);
        Assert.Equal("SEK", added!.Currency);
    }

    [Fact]
    public async Task ExecuteAsync_WithCurrency_UsesIt()
    {
        var service = CreateService("owner@example.com");

        var result = await service.ExecuteAsync(new CreateHouseholdRequest { Name = "Home", Currency = "EUR" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("EUR", result.Value.Currency);
    }

    private CreateHouseholdService CreateService(params string[] creatorEmails) =>
        new(
            _householdRepository.Object,
            _memberRepository.Object,
            _currentUser.Object,
            new HouseholdOptions { CreatorEmails = [.. creatorEmails] });
}
