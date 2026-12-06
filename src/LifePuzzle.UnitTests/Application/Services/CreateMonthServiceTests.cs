using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.CreateMonth;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class CreateMonthServiceTests
{
    private readonly Mock<IHouseholdRepository> _householdRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<IMonthRepository> _monthRepository = new();
    private readonly CreateMonthService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _a = Guid.NewGuid();
    private readonly Guid _b = Guid.NewGuid();

    public CreateMonthServiceTests()
    {
        _service = new CreateMonthService(_householdRepository.Object, _memberRepository.Object, _monthRepository.Object);
        _householdRepository.Setup(r => r.ExistsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _memberRepository.Setup(r => r.GetIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([_a, _b]);
        _memberRepository.Setup(r => r.GetAdultIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([_a, _b]);
    }

    [Fact]
    public async Task ExecuteAsync_WithNullParticipants_UsesAllHouseholdAdults()
    {
        Month? added = null;
        _monthRepository.Setup(r => r.Add(It.IsAny<Month>())).Callback<Month>(m => added = m);

        var result = await _service.ExecuteAsync(Command(participantIds: null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([_a, _b], result.Value.ParticipantIds);
        Assert.Equal("New", result.Value.Status);
        Assert.Null(result.Value.SettledAtUtc);
        Assert.Null(result.Value.CopiedFromMonthId);
        Assert.NotNull(added);
        _monthRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WithNullParticipants_LeavesChildrenOut()
    {
        // _b is a child: it is a household member, but not an adult.
        _memberRepository.Setup(r => r.GetAdultIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([_a]);

        var result = await _service.ExecuteAsync(Command(participantIds: null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([_a], result.Value.ParticipantIds);
    }

    [Fact]
    public async Task ExecuteAsync_WithExplicitParticipants_CanIncludeChildren()
    {
        _memberRepository.Setup(r => r.GetAdultIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([_a]);

        var result = await _service.ExecuteAsync(Command(participantIds: [_a, _b]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([_a, _b], result.Value.ParticipantIds);
    }

    [Fact]
    public async Task ExecuteAsync_WhenHouseholdHasOnlyChildrenAndNoParticipantsGiven_ReturnsInvalidParticipants()
    {
        _memberRepository.Setup(r => r.GetAdultIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var result = await _service.ExecuteAsync(Command(participantIds: null), CancellationToken.None);

        Assert.Equal("Month.InvalidParticipants", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_WhenHouseholdHasNoMembers_ReturnsInvalidParticipants()
    {
        _memberRepository.Setup(r => r.GetIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _memberRepository.Setup(r => r.GetAdultIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var result = await _service.ExecuteAsync(Command(participantIds: null), CancellationToken.None);

        Assert.Equal("Month.InvalidParticipants", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_WithForeignMemberId_ReturnsInvalidParticipants()
    {
        var result = await _service.ExecuteAsync(Command(participantIds: [_a, Guid.NewGuid()]), CancellationToken.None);

        Assert.Equal("Month.InvalidParticipants", result.Error!.Code);
        _monthRepository.Verify(r => r.Add(It.IsAny<Month>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenMonthExists_ReturnsConflict()
    {
        _monthRepository.Setup(r => r.ExistsAsync(_householdId, 2026, 12, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _service.ExecuteAsync(Command(participantIds: null), CancellationToken.None);

        Assert.Equal("Month.AlreadyExists", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_WhenHouseholdMissing_ReturnsNotFound()
    {
        _householdRepository.Setup(r => r.ExistsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _service.ExecuteAsync(Command(participantIds: null), CancellationToken.None);

        Assert.Equal("Household.NotFound", result.Error!.Code);
    }

    private CreateMonthCommand Command(List<Guid>? participantIds) =>
        new(_householdId, new CreateMonthRequest { Year = 2026, Month = 12, FoodBudget = 8000m, ParticipantIds = participantIds });
}
