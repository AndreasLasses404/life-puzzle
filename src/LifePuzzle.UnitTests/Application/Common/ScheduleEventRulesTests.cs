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
        var result = ScheduleEventRules.Validate(Start, End, false, null, null);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public void Validate_RepeatDays_ReturnsTheParsedWeekdays()
    {
        var result = ScheduleEventRules.Validate(Start, End, false, ["Monday", "Friday"], new DateOnly(2027, 1, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Friday], result.Value);
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    public void Validate_StartOrEndWithAnOffset_IsInvalid(DateTimeKind kind)
    {
        AssertInvalid(ScheduleEventRules.Validate(DateTime.SpecifyKind(Start, kind), End, false, null, null));
        AssertInvalid(ScheduleEventRules.Validate(Start, DateTime.SpecifyKind(End, kind), false, null, null));
    }

    [Fact]
    public void Validate_EndNotAfterStart_IsInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, Start, false, null, null));
        AssertInvalid(ScheduleEventRules.Validate(Start, Start.AddMinutes(-1), false, null, null));
    }

    [Fact]
    public void Validate_AllDayNotAtMidnight_IsInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, End, true, null, null));
        AssertInvalid(ScheduleEventRules.Validate(new DateTime(2026, 12, 7), new DateTime(2026, 12, 8, 0, 0, 1), true, null, null));
        Assert.True(ScheduleEventRules.Validate(new DateTime(2026, 12, 7), new DateTime(2026, 12, 8), true, null, null).IsSuccess);
    }

    [Fact]
    public void Validate_YearsOutside2000To2100_AreInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(new DateTime(1999, 12, 31, 8, 0, 0), new DateTime(2000, 1, 1, 8, 0, 0), false, null, null));
        AssertInvalid(ScheduleEventRules.Validate(new DateTime(2100, 12, 31, 8, 0, 0), new DateTime(2101, 1, 1, 8, 0, 0), false, null, null));
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["Monday"], new DateOnly(2101, 1, 1)));
    }

    [Fact]
    public void Validate_UnknownOrDuplicateWeekdays_AreInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["Monday", "Funday"], null));
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["monday"], null));
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["1"], null));
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["Monday", "Monday"], null));
    }

    [Fact]
    public void Validate_RepeatingLongerThan24Hours_IsInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, Start.AddHours(24).AddSeconds(1), false, ["Monday"], null));
        Assert.True(ScheduleEventRules.Validate(Start, Start.AddHours(24), false, ["Monday"], null).IsSuccess);
        Assert.True(ScheduleEventRules.Validate(Start, Start.AddDays(3), false, null, null).IsSuccess);
    }

    [Fact]
    public void Validate_RepeatDaysWithoutTheStartWeekday_IsInvalid()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["Tuesday", "Wednesday"], null));
    }

    [Fact]
    public void Validate_RepeatUntil_NeedsRepeatDaysAndAtLeastTheStartDate()
    {
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, [], new DateOnly(2027, 1, 1)));
        AssertInvalid(ScheduleEventRules.Validate(Start, End, false, ["Monday"], new DateOnly(2026, 12, 6)));
        Assert.True(ScheduleEventRules.Validate(Start, End, false, ["Monday"], new DateOnly(2026, 12, 7)).IsSuccess);
    }

    private static void AssertInvalid(Result<IReadOnlyList<DayOfWeek>> result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
    }
}
