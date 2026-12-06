using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.SetMonthStatus;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class SetMonthStatusServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private readonly Mock<IMonthRepository> _monthRepository = new();
    private readonly SetMonthStatusService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Month _month;

    public SetMonthStatusServiceTests()
    {
        _service = new SetMonthStatusService(_monthRepository.Object, new FixedTimeProvider(Now));
        _month = Month.Create(_householdId, 2026, 12, 0m, [Guid.NewGuid()]);
        _monthRepository.Setup(r => r.GetAsync(_householdId, _month.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_month);
    }

    [Fact]
    public async Task ExecuteAsync_Settled_SettlesWithCurrentTimeAndSaves()
    {
        var result = await _service.ExecuteAsync(Command("Settled"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Settled", result.Value.Status);
        Assert.Equal(Now, result.Value.SettledAtUtc);
        Assert.Equal(MonthStatus.Settled, _month.Status);
        _monthRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_SettledAgain_KeepsTheOriginalTimestamp()
    {
        var first = Now.AddDays(-1);
        _month.Settle(first);

        var result = await _service.ExecuteAsync(Command("Settled"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(first, result.Value.SettledAtUtc);
        _monthRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_Open_ReopensAndClearsTimestamp()
    {
        _month.Settle(Now.AddDays(-1));

        var result = await _service.ExecuteAsync(Command("Open"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Open", result.Value.Status);
        Assert.Null(result.Value.SettledAtUtc);
    }

    [Fact]
    public async Task ExecuteAsync_OpenOnOpenMonth_SucceedsWithoutChanges()
    {
        _month.MarkEdited();

        var result = await _service.ExecuteAsync(Command("Open"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MonthStatus.Open, _month.Status);
        Assert.Null(_month.SettledAtUtc);
        _monthRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("New")]
    [InlineData("Closed")]
    [InlineData("")]
    [InlineData("settled ")]
    public async Task ExecuteAsync_StatusOtherThanOpenOrSettled_ReturnsValidationError(string status)
    {
        var result = await _service.ExecuteAsync(Command(status), CancellationToken.None);

        Assert.Equal("Month.InvalidStatus", result.Error!.Code);
        Assert.Equal(MonthStatus.New, _month.Status);
        _monthRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_MonthMissing_ReturnsNotFound()
    {
        var command = new SetMonthStatusCommand(new MonthKey(_householdId, Guid.NewGuid()), new SetMonthStatusRequest { Status = "Settled" });

        var result = await _service.ExecuteAsync(command, CancellationToken.None);

        Assert.Equal("Month.NotFound", result.Error!.Code);
    }

    private SetMonthStatusCommand Command(string status) =>
        new(new MonthKey(_householdId, _month.Id), new SetMonthStatusRequest { Status = status });

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
