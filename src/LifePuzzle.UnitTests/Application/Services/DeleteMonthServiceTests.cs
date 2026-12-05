using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.DeleteMonth;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class DeleteMonthServiceTests
{
    private readonly Mock<IMonthRepository> _monthRepository = new();
    private readonly DeleteMonthService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Month _month;

    public DeleteMonthServiceTests()
    {
        _service = new DeleteMonthService(_monthRepository.Object);
        _month = Month.Create(_householdId, 2026, 12, 0m, [Guid.NewGuid()]);
        _monthRepository.Setup(r => r.GetAsync(_householdId, _month.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_month);
    }

    [Fact]
    public async Task ExecuteAsync_OpenMonth_RemovesAndSaves()
    {
        _month.MarkEdited();

        var result = await _service.ExecuteAsync(new MonthKey(_householdId, _month.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _monthRepository.Verify(r => r.Remove(_month), Times.Once);
        _monthRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_SettledMonth_ReturnsConflictAndRemovesNothing()
    {
        _month.Settle(DateTimeOffset.UtcNow);

        var result = await _service.ExecuteAsync(new MonthKey(_householdId, _month.Id), CancellationToken.None);

        Assert.Equal("Month.Settled", result.Error!.Code);
        _monthRepository.Verify(r => r.Remove(It.IsAny<Month>()), Times.Never);
        _monthRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_MonthMissing_ReturnsNotFound()
    {
        var result = await _service.ExecuteAsync(new MonthKey(_householdId, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("Month.NotFound", result.Error!.Code);
    }
}
