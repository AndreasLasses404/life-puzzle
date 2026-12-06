using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetScheduleEvents;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Schedule;
using Moq;

namespace LifePuzzle.UnitTests.Application.Queries;

public class GetScheduleEventsQueryTests
{
    private readonly Mock<IScheduleEventRepository> _events = new();
    private readonly GetScheduleEventsQuery _query;
    private readonly Guid _householdId = Guid.NewGuid();

    public GetScheduleEventsQueryTests()
    {
        _query = new GetScheduleEventsQuery(_events.Object);
    }

    [Fact]
    public async Task ExecuteAsync_AsksTheRepositoryForTheHalfOpenRangeAndTheMembers()
    {
        var memberId = Guid.NewGuid();
        Setup();

        var result = await _query.ExecuteAsync(
            Request(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), memberIds: [memberId]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _events.Verify(r => r.GetCandidatesAsync(
            _householdId,
            new DateTime(2026, 12, 1),
            new DateTime(2027, 1, 1),
            It.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == memberId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ExpandsSortsAndPagesTheOccurrences()
    {
        var weekly = ScheduleEvent.Create(
            _householdId, "Gym", null, null,
            new DateTime(2026, 12, 7, 8, 0, 0), new DateTime(2026, 12, 7, 9, 0, 0), false,
            [DayOfWeek.Monday, DayOfWeek.Thursday], null);
        var oneOff = ScheduleEvent.Create(
            _householdId, "Dentist", null, null,
            new DateTime(2026, 12, 8, 10, 0, 0), new DateTime(2026, 12, 8, 11, 0, 0), false, [], null);
        Setup(weekly, oneOff);

        // 7 Dec (Gym), 8 Dec (Dentist), 10 Dec (Gym), 14 Dec (Gym); 17 Dec is outside the range.
        var first = await _query.ExecuteAsync(Request(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 16), page: 1, pageSize: 3), CancellationToken.None);
        var second = await _query.ExecuteAsync(Request(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 16), page: 2, pageSize: 3), CancellationToken.None);

        Assert.Equal(4, first.Value.TotalCount);
        Assert.Equal(
            [new DateTime(2026, 12, 7, 8, 0, 0), new DateTime(2026, 12, 8, 10, 0, 0), new DateTime(2026, 12, 10, 8, 0, 0)],
            first.Value.Items.Select(i => i.Start));
        Assert.Equal([new DateTime(2026, 12, 14, 8, 0, 0)], second.Value.Items.Select(i => i.Start));
        Assert.Equal(2, first.Value.TotalPages);
        Assert.Equal(2, second.Value.Page);
        Assert.Equal(4, second.Value.TotalCount);
    }

    [Fact]
    public async Task ExecuteAsync_OrdersByStartThenEndThenTitleThenId()
    {
        var start = new DateTime(2026, 12, 7, 8, 0, 0);
        var longer = ScheduleEvent.Create(_householdId, "A", null, null, start, start.AddHours(2), false, [], null);
        var shorterB = ScheduleEvent.Create(_householdId, "B", null, null, start, start.AddHours(1), false, [], null);
        var shorterA = ScheduleEvent.Create(_householdId, "A", null, null, start, start.AddHours(1), false, [], null);
        Setup(longer, shorterB, shorterA);

        var result = await _query.ExecuteAsync(Request(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 7)), CancellationToken.None);

        // Same start: the shorter ends first; the same end is ordered by title.
        Assert.Equal(["A until 09", "B until 09", "A until 10"], result.Value.Items.Select(i => $"{i.Title} until {i.End:HH}"));
    }

    [Fact]
    public async Task ExecuteAsync_ToBeforeFrom_IsInvalid()
    {
        var result = await _query.ExecuteAsync(Request(new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 1)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ScheduleEvent.InvalidRange", result.Error!.Code);
        _events.Verify(r => r.GetCandidatesAsync(
            It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_SpanIsLimitedTo62Days()
    {
        Setup();

        var allowed = await _query.ExecuteAsync(Request(new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 31)), CancellationToken.None);
        var tooLong = await _query.ExecuteAsync(Request(new DateOnly(2026, 12, 1), new DateOnly(2027, 2, 1)), CancellationToken.None);

        Assert.True(allowed.IsSuccess);
        Assert.True(tooLong.IsFailure);
    }

    [Fact]
    public async Task ExecuteAsync_YearsOutside2000To2100_AreInvalid()
    {
        Setup();

        var early = await _query.ExecuteAsync(Request(new DateOnly(1999, 12, 30), new DateOnly(1999, 12, 31)), CancellationToken.None);
        var late = await _query.ExecuteAsync(Request(new DateOnly(2101, 1, 1), new DateOnly(2101, 1, 2)), CancellationToken.None);

        Assert.True(early.IsFailure);
        Assert.True(late.IsFailure);
    }

    private void Setup(params ScheduleEvent[] events) =>
        _events.Setup(r => r.GetCandidatesAsync(
                _householdId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<IReadOnlyCollection<Guid>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(events);

    private GetScheduleEventsRequest Request(
        DateOnly from,
        DateOnly to,
        Guid[]? memberIds = null,
        int page = 1,
        int pageSize = 20) =>
        new(_householdId, from, to, memberIds ?? [], new PagedRequest(page, pageSize));
}
