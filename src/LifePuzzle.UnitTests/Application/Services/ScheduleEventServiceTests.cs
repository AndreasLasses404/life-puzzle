using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.CreateScheduleEvent;
using LifePuzzle.Application.Services.DeleteScheduleEvent;
using LifePuzzle.Application.Services.UpdateScheduleEvent;
using LifePuzzle.Contracts.Schedule;
using LifePuzzle.Domain.Members;
using LifePuzzle.Domain.Schedule;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class ScheduleEventServiceTests
{
    private const string CallerUserId = "caller-uid";

    private static readonly DateTime Start = new(2026, 12, 7, 8, 0, 0);
    private static readonly DateTime End = new(2026, 12, 7, 9, 0, 0);

    private readonly Mock<IScheduleEventRepository> _events = new();
    private readonly Mock<IMemberRepository> _members = new();
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _callerMemberId = Guid.NewGuid();
    private readonly Member _otherAdult;
    private readonly Member _child;
    private readonly Guid _otherMemberId;
    private readonly CreateScheduleEventService _create;
    private readonly UpdateScheduleEventService _update;
    private readonly DeleteScheduleEventService _delete;

    public ScheduleEventServiceTests()
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(u => u.UserId).Returns(CallerUserId);
        _members.Setup(r => r.GetMembershipAsync(_householdId, CallerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdMembership(_callerMemberId, MemberRole.Member));
        _otherAdult = Member.Create(_householdId, "Mira");
        _child = Member.Create(_householdId, "Elsa", MemberRole.Member, MemberKind.Child);
        _otherMemberId = _otherAdult.Id;
        _members.Setup(r => r.GetIdsAsync(_householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { _callerMemberId, _otherAdult.Id, _child.Id });
        _members.Setup(r => r.GetAsync(_householdId, _otherAdult.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_otherAdult);
        _members.Setup(r => r.GetAsync(_householdId, _child.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_child);

        var writeAccess = new ScheduleEventWriteAccess(_members.Object, currentUser.Object);
        _create = new CreateScheduleEventService(_events.Object, _members.Object, writeAccess);
        _update = new UpdateScheduleEventService(_events.Object, _members.Object, writeAccess);
        _delete = new DeleteScheduleEventService(_events.Object, writeAccess);
    }

    [Fact]
    public async Task Create_ForAChild_StoresTheCallerAsCreator()
    {
        ScheduleEvent? added = null;
        _events.Setup(r => r.Add(It.IsAny<ScheduleEvent>())).Callback<ScheduleEvent>(e => added = e);

        var result = await _create.ExecuteAsync(
            new CreateScheduleEventCommand(_householdId, new CreateScheduleEventRequest
            {
                Title = "Dentist",
                MemberId = _child.Id,
                Start = Start,
                End = End,
            }),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(_child.Id, result.Value.MemberId);
        Assert.Equal(_callerMemberId, result.Value.CreatedByMemberId);
        Assert.NotNull(added);
        _events.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_ForAnotherAdult_IsForbiddenAndSavesNothing()
    {
        var result = await _create.ExecuteAsync(
            new CreateScheduleEventCommand(_householdId, new CreateScheduleEventRequest
            {
                Title = "Dentist",
                MemberId = _otherAdult.Id,
                Start = Start,
                End = End,
            }),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ScheduleEvent.NotYourEvent", result.Error!.Code);
        _events.Verify(r => r.Add(It.IsAny<ScheduleEvent>()), Times.Never);
    }

    [Fact]
    public async Task Create_ForTheWholeHousehold_NeedsNoMemberCheck()
    {
        var result = await _create.ExecuteAsync(
            new CreateScheduleEventCommand(_householdId, new CreateScheduleEventRequest { Title = "Party", Start = Start, End = End }),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.MemberId);
    }

    [Fact]
    public async Task Create_WithWeekdays_ReturnsThemAsNames()
    {
        var result = await _create.ExecuteAsync(
            new CreateScheduleEventCommand(_householdId, new CreateScheduleEventRequest
            {
                Title = "Gym",
                Start = Start,
                End = End,
                RepeatDays = ["Wednesday", "Monday"],
                RepeatUntil = new DateOnly(2027, 1, 31),
            }),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Monday", "Wednesday"], result.Value.RepeatDays);
        Assert.Equal(new DateOnly(2027, 1, 31), result.Value.RepeatUntil);
    }

    [Fact]
    public async Task Create_ForAMemberOfAnotherHousehold_IsInvalid()
    {
        var result = await _create.ExecuteAsync(
            new CreateScheduleEventCommand(_householdId, new CreateScheduleEventRequest
            {
                Title = "Dentist",
                MemberId = Guid.NewGuid(),
                Start = Start,
                End = End,
            }),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        _events.Verify(r => r.Add(It.IsAny<ScheduleEvent>()), Times.Never);
    }

    [Fact]
    public async Task Create_WithInvalidTimes_IsInvalidAndSavesNothing()
    {
        var result = await _create.ExecuteAsync(
            new CreateScheduleEventCommand(_householdId, new CreateScheduleEventRequest
            {
                Title = "Backwards",
                Start = End,
                End = Start,
            }),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        _events.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_WhenTheCallerIsNotAMember_ReturnsHouseholdNotFound()
    {
        var stranger = new Mock<ICurrentUser>();
        stranger.SetupGet(u => u.UserId).Returns("stranger");
        var service = new CreateScheduleEventService(
            _events.Object, _members.Object, new ScheduleEventWriteAccess(_members.Object, stranger.Object));

        var result = await service.ExecuteAsync(
            new CreateScheduleEventCommand(_householdId, new CreateScheduleEventRequest { Title = "x", Start = Start, End = End }),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error!.Type);
    }

    [Fact]
    public async Task Update_ReplacesTheEventAndKeepsTheCreator()
    {
        var existing = ScheduleEvent.Create(_householdId, "Old", null, _otherMemberId, Start, End, false, [], null);
        _events.Setup(r => r.GetAsync(_householdId, existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await _update.ExecuteAsync(
            new UpdateScheduleEventCommand(
                new ScheduleEventKey(_householdId, existing.Id),
                new UpdateScheduleEventRequest { Title = "New", MemberId = _callerMemberId, Start = Start.AddDays(1), End = End.AddDays(1) }),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("New", result.Value.Title);
        Assert.Equal(_callerMemberId, result.Value.MemberId);
        Assert.Equal(_otherMemberId, result.Value.CreatedByMemberId);
        _events.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_AnotherAdultsEvent_IsForbiddenAndSavesNothing()
    {
        var existing = ScheduleEvent.Create(_householdId, "Old", _otherAdult.Id, _otherAdult.Id, Start, End, false, [], null);
        _events.Setup(r => r.GetAsync(_householdId, existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await _update.ExecuteAsync(
            new UpdateScheduleEventCommand(
                new ScheduleEventKey(_householdId, existing.Id),
                new UpdateScheduleEventRequest { Title = "Mine now", MemberId = _callerMemberId, Start = Start, End = End }),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ScheduleEvent.NotYourEvent", result.Error!.Code);
        Assert.Equal("Old", existing.Title);
        _events.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_MovingAnEventToAnotherAdult_IsForbidden()
    {
        var existing = ScheduleEvent.Create(_householdId, "Old", _callerMemberId, _callerMemberId, Start, End, false, [], null);
        _events.Setup(r => r.GetAsync(_householdId, existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await _update.ExecuteAsync(
            new UpdateScheduleEventCommand(
                new ScheduleEventKey(_householdId, existing.Id),
                new UpdateScheduleEventRequest { Title = "Yours", MemberId = _otherAdult.Id, Start = Start, End = End }),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ScheduleEvent.NotYourEvent", result.Error!.Code);
        _events.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_UnknownEvent_IsNotFound()
    {
        var result = await _update.ExecuteAsync(
            new UpdateScheduleEventCommand(
                new ScheduleEventKey(_householdId, Guid.NewGuid()),
                new UpdateScheduleEventRequest { Title = "x", Start = Start, End = End }),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ScheduleEvent.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task Update_WithInvalidBody_IsInvalidAndSavesNothing()
    {
        var existing = ScheduleEvent.Create(_householdId, "Old", null, null, Start, End, false, [], null);
        _events.Setup(r => r.GetAsync(_householdId, existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await _update.ExecuteAsync(
            new UpdateScheduleEventCommand(
                new ScheduleEventKey(_householdId, existing.Id),
                new UpdateScheduleEventRequest { Title = "x", Start = Start, End = End, RepeatDays = ["Tuesday"] }),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        Assert.Equal("Old", existing.Title);
        _events.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Delete_RemovesTheEvent()
    {
        var existing = ScheduleEvent.Create(_householdId, "Old", null, null, Start, End, false, [], null);
        _events.Setup(r => r.GetAsync(_householdId, existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await _delete.ExecuteAsync(new ScheduleEventKey(_householdId, existing.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _events.Verify(r => r.Remove(existing), Times.Once);
        _events.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Delete_AnotherAdultsEvent_IsForbiddenAndRemovesNothing()
    {
        var existing = ScheduleEvent.Create(_householdId, "Old", _otherAdult.Id, _otherAdult.Id, Start, End, false, [], null);
        _events.Setup(r => r.GetAsync(_householdId, existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await _delete.ExecuteAsync(new ScheduleEventKey(_householdId, existing.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ScheduleEvent.NotYourEvent", result.Error!.Code);
        _events.Verify(r => r.Remove(It.IsAny<ScheduleEvent>()), Times.Never);
    }

    [Fact]
    public async Task Delete_UnknownEvent_IsNotFound()
    {
        var result = await _delete.ExecuteAsync(new ScheduleEventKey(_householdId, Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ScheduleEvent.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task Delete_WhenAlreadyDeletedMeanwhile_IsNotFound()
    {
        var existing = ScheduleEvent.Create(_householdId, "Old", null, null, Start, End, false, [], null);
        _events.Setup(r => r.GetAsync(_householdId, existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        _events.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("gone", new Exception()));

        var result = await _delete.ExecuteAsync(new ScheduleEventKey(_householdId, existing.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error!.Type);
    }
}
