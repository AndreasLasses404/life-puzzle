using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;

namespace LifePuzzle.UnitTests.Application.Common;

public class ScheduleEventRulesTests
{
    private static readonly DateTime Start = new(2026, 12, 7, 8, 0, 0); // a Monday
    private static readonly DateTime End = new(2026, 12, 7, 9, 0, 0);

    [Fact]
    public void Validate_OneOff_Succeeds()
    {
        var result = ScheduleEventRules.Validate(Start, End, false, null, null, Guid.NewGuid(), null);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public void Validate_UserMayNotCreateForOtherMembers_Succeeds()
    {
        var callerId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        var result = ScheduleEventRules.Validate(Start, End, false, null, null, callerId, requestId);

        Assert.True(result.IsFailure);
        Assert.Equal("A member cannot create a schedule event for other members.", result.Error!.Message);
    }

    [Fact]
    public void Validate_UserMayCreateForSelf_Succeeds()
    {
        var callerId = Guid.NewGuid();
        var requestId = callerId;
        var result = ScheduleEventRules.Validate(Start, End, false, null, null, callerId, requestId);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Validate_RepeatDays_ReturnsTheParsedWeekdays()
    {
        var result = ScheduleEventRules.Validate(Start, End, false, ["Monday", "Friday"], new DateOnly(2027, 1, 1), Guid.NewGuid(), null);

        Assert.True(result.IsSuccess);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Friday], result.Value);
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    public void Validate_StartOrEndWithAnOffset_IsInvalid(DateTimeKind kind)
    {
        AssertInvalid(ScheduleEventRules.Validate(DateTime.SpecifyKind(Start, kind), End, false, null, null, Guid.NewGuid(), null));
        AssertInvalid(ScheduleEventRules.Validate(Start, DateTime.SpecifyKind(End, kind), false, null, null, Guid.NewGuid(), null));
    }

    [Fact]
    public void Validate_EndNotAfterStart_IsInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, Start, false, null, null, Guid.NewGuid(), null));
        AssertInvalid(ScheduleEventRules.Validate(Start, Start.AddMinutes(-1), false, null, null, Guid.NewGuid(), null));
    }

    [Fact]
    public void Validate_AllDayNotAtMidnight_IsInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, End, true, null, null, Guid.NewGuid(), null));
        AssertInvalid(ScheduleEventRules.Validate(new DateTime(2026, 12, 7), new DateTime(2026, 12, 8, 0, 0, 1), true, null, null, Guid.NewGuid(), null));
        Assert.True(ScheduleEventRules.Validate(new DateTime(2026, 12, 7), new DateTime(2026, 12, 8), true, null, null, Guid.NewGuid(), null).IsSuccess);
    }

    [Fact]
    public void Validate_YearsOutside2000To2100_AreInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(new DateTime(1999, 12, 31, 8, 0, 0), new DateTime(2000, 1, 1, 8, 0, 0), false, null, null, Guid.NewGuid(), null));
        AssertInvalid(ScheduleEventRules.Validate(new DateTime(2100, 12, 31, 8, 0, 0), new DateTime(2101, 1, 1, 8, 0, 0), false, null, null, Guid.NewGuid(), null));
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["Monday"], new DateOnly(2101, 1, 1), Guid.NewGuid(), null));
    }

    [Fact]
    public void Validate_UnknownOrDuplicateWeekdays_AreInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["Monday", "Funday"], null, Guid.NewGuid(), null));
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["monday"], null, Guid.NewGuid(), null));
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["1"], null, Guid.NewGuid(), null));
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["Monday", "Monday"], null, Guid.NewGuid(), null));
    }

    [Fact]
    public void Validate_RepeatingLongerThan24Hours_IsInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, Start.AddHours(24).AddSeconds(1), false, ["Monday"], null, Guid.NewGuid(), null));
        Assert.True(ScheduleEventRules.Validate(Start, Start.AddHours(24), false, ["Monday"], null, Guid.NewGuid(), null).IsSuccess);
        Assert.True(ScheduleEventRules.Validate(Start, Start.AddDays(3), false, null, null, Guid.NewGuid(), null).IsSuccess);
    }

    [Fact]
    public void Validate_RepeatDaysWithoutTheStartWeekday_IsInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["Tuesday", "Wednesday"], null, Guid.NewGuid(), null));
    }

    [Fact]
    public void Validate_RepeatUntil_NeedsRepeatDaysAndAtLeastTheStartDate()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, [], new DateOnly(2027, 1, 1), Guid.NewGuid(), null));
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["Monday"], new DateOnly(2026, 12, 6), Guid.NewGuid(), null));
        Assert.True(ScheduleEventRules.Validate(Start, End, false, ["Monday"], new DateOnly(2026, 12, 7), Guid.NewGuid(), null).IsSuccess);
    }

    private static void AssertInvalid(Result<IReadOnlyList<DayOfWeek>> result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
    }
}
