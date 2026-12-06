using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.Schedule;

namespace LifePuzzle.UnitTests.Domain;

public class ScheduleEventTests
{
    private static readonly DateTime Start = new(2026, 12, 7, 8, 0, 0); // a Monday
    private static readonly DateTime End = new(2026, 12, 7, 9, 0, 0);

    [Fact]
    public void Create_StoresEverythingAndTrimsTheTitle()
    {
        var householdId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();

        var scheduleEvent = ScheduleEvent.Create(
            householdId, " Dentist ", memberId, creatorId, Start, End, false, [], null);

        Assert.Equal(householdId, scheduleEvent.HouseholdId);
        Assert.Equal("Dentist", scheduleEvent.Title);
        Assert.Equal(memberId, scheduleEvent.MemberId);
        Assert.Equal(creatorId, scheduleEvent.CreatedByMemberId);
        Assert.Equal((Start, End), (scheduleEvent.Start, scheduleEvent.End));
        Assert.False(scheduleEvent.IsRecurring);
        Assert.Empty(scheduleEvent.RepeatDays);
    }

    [Fact]
    public void Create_WithRepeatDays_ListsThemMondayFirst()
    {
        var scheduleEvent = ScheduleEvent.Create(
            Guid.NewGuid(), "Gym", null, null, Start, End, false,
            [DayOfWeek.Sunday, DayOfWeek.Wednesday, DayOfWeek.Monday], new DateOnly(2027, 1, 31));

        Assert.True(scheduleEvent.IsRecurring);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Sunday], scheduleEvent.RepeatDays);
        Assert.Equal(new DateOnly(2027, 1, 31), scheduleEvent.RepeatUntil);
    }

    [Fact]
    public void Update_ReplacesEverythingButTheCreator()
    {
        var creatorId = Guid.NewGuid();
        var scheduleEvent = ScheduleEvent.Create(Guid.NewGuid(), "Old", null, creatorId, Start, End, false, [], null);
        var memberId = Guid.NewGuid();

        scheduleEvent.Update("New", memberId, Start.AddDays(1), End.AddDays(2), false, [], null);

        Assert.Equal("New", scheduleEvent.Title);
        Assert.Equal(memberId, scheduleEvent.MemberId);
        Assert.Equal(Start.AddDays(1), scheduleEvent.Start);
        Assert.Equal(creatorId, scheduleEvent.CreatedByMemberId);
    }

    [Fact]
    public void Update_BackToOneOff_ClearsTheRepeat()
    {
        var scheduleEvent = ScheduleEvent.Create(
            Guid.NewGuid(), "Gym", null, null, Start, End, false, [DayOfWeek.Monday], new DateOnly(2027, 1, 1));

        scheduleEvent.Update("Gym", null, Start, End, false, [], null);

        Assert.Empty(scheduleEvent.RepeatDays);
        Assert.Null(scheduleEvent.RepeatUntil);
    }

    [Fact]
    public void Create_AllDay_AtMidnight_IsAllowed()
    {
        var scheduleEvent = ScheduleEvent.Create(
            Guid.NewGuid(), "Holiday", null, null, new DateTime(2026, 12, 6), new DateTime(2026, 12, 7), true, [], null);

        Assert.True(scheduleEvent.IsAllDay);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutTitle_Throws(string title)
    {
        Assert.Throws<DomainException>(() => ScheduleEvent.Create(Guid.NewGuid(), title, null, null, Start, End, false, [], null));
    }

    [Fact]
    public void Create_WithTooLongTitle_Throws()
    {
        var title = new string('x', ScheduleEvent.MaxTitleLength + 1);

        Assert.Throws<DomainException>(() => ScheduleEvent.Create(Guid.NewGuid(), title, null, null, Start, End, false, [], null));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-60)]
    public void Create_WithEndNotAfterStart_Throws(int minutesAfterStart)
    {
        Assert.Throws<DomainException>(() =>
            ScheduleEvent.Create(Guid.NewGuid(), "x", null, null, Start, Start.AddMinutes(minutesAfterStart), false, [], null));
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    public void Create_WithAKindOtherThanUnspecified_Throws(DateTimeKind kind)
    {
        var start = DateTime.SpecifyKind(Start, kind);

        Assert.Throws<DomainException>(() => ScheduleEvent.Create(Guid.NewGuid(), "x", null, null, start, End, false, [], null));
    }

    [Fact]
    public void Create_OutsideTheSupportedYears_Throws()
    {
        Assert.Throws<DomainException>(() =>
            ScheduleEvent.Create(Guid.NewGuid(), "x", null, null, new DateTime(1999, 12, 31, 8, 0, 0), new DateTime(1999, 12, 31, 9, 0, 0), false, [], null));
        Assert.Throws<DomainException>(() =>
            ScheduleEvent.Create(Guid.NewGuid(), "x", null, null, new DateTime(2100, 12, 31, 8, 0, 0), new DateTime(2101, 1, 1, 8, 0, 0), false, [], null));
    }

    [Fact]
    public void Create_AllDayNotAtMidnight_Throws()
    {
        Assert.Throws<DomainException>(() => ScheduleEvent.Create(Guid.NewGuid(), "x", null, null, Start, End, true, [], null));
    }

    [Fact]
    public void Create_RepeatingLongerThan24Hours_Throws()
    {
        Assert.Throws<DomainException>(() =>
            ScheduleEvent.Create(Guid.NewGuid(), "x", null, null, Start, Start.AddHours(24).AddMinutes(1), false, [DayOfWeek.Monday], null));
    }

    [Fact]
    public void Create_RepeatingExactly24Hours_IsAllowed()
    {
        var scheduleEvent = ScheduleEvent.Create(
            Guid.NewGuid(), "x", null, null, Start, Start.AddHours(24), false, [DayOfWeek.Monday], null);

        Assert.True(scheduleEvent.IsRecurring);
    }

    [Fact]
    public void Create_RepeatDaysWithoutTheStartWeekday_Throws()
    {
        Assert.Throws<DomainException>(() =>
            ScheduleEvent.Create(Guid.NewGuid(), "x", null, null, Start, End, false, [DayOfWeek.Tuesday], null));
    }

    [Fact]
    public void Create_DuplicateRepeatDays_Throws()
    {
        Assert.Throws<DomainException>(() =>
            ScheduleEvent.Create(Guid.NewGuid(), "x", null, null, Start, End, false, [DayOfWeek.Monday, DayOfWeek.Monday], null));
    }

    [Fact]
    public void Create_RepeatUntilWithoutRepeatDays_Throws()
    {
        Assert.Throws<DomainException>(() =>
            ScheduleEvent.Create(Guid.NewGuid(), "x", null, null, Start, End, false, [], new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void Create_RepeatUntilBeforeTheStartDate_Throws()
    {
        Assert.Throws<DomainException>(() =>
            ScheduleEvent.Create(Guid.NewGuid(), "x", null, null, Start, End, false, [DayOfWeek.Monday], new DateOnly(2026, 12, 6)));
    }

    [Fact]
    public void Create_RepeatUntilOnTheStartDate_IsAllowed()
    {
        var scheduleEvent = ScheduleEvent.Create(
            Guid.NewGuid(), "x", null, null, Start, End, false, [DayOfWeek.Monday], new DateOnly(2026, 12, 7));

        Assert.Equal(new DateOnly(2026, 12, 7), scheduleEvent.RepeatUntil);
    }
}
