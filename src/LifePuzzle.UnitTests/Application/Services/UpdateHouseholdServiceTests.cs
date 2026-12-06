using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.UpdateHousehold;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Members;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class UpdateHouseholdServiceTests
{
    private readonly Mock<IHouseholdRepository> _householdRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly Household _household = Household.Create("Home");
    private readonly UpdateHouseholdService _service;

    public UpdateHouseholdServiceTests()
    {
        _currentUser.SetupGet(u => u.UserId).Returns("owner-uid");
        _householdRepository.Setup(r => r.GetByIdAsync(_household.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_household);
        _memberRepository
            .Setup(r => r.GetMembershipAsync(_household.Id, "owner-uid", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdMembership(Guid.NewGuid(), MemberRole.Owner));
        _service = new UpdateHouseholdService(_householdRepository.Object, _memberRepository.Object, _currentUser.Object);
    }

    [Fact]
    public async Task ExecuteAsync_WithCurrency_ChangesIt()
    {
        var result = await _service.ExecuteAsync(Command("Home", "EUR"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("EUR", result.Value.Currency);
        Assert.Equal("EUR", _household.Currency);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutCurrency_KeepsCurrent()
    {
        _household.ChangeCurrency("NOK");

        var result = await _service.ExecuteAsync(Command("Cabin", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Cabin", result.Value.Name);
        Assert.Equal("NOK", result.Value.Currency);
    }

    private UpdateHouseholdCommand Command(string name, string? currency) =>
        new(_household.Id, new UpdateHouseholdRequest { Name = name, Currency = currency });
}
