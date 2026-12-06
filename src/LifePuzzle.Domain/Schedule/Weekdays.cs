namespace LifePuzzle.Domain.Schedule;

/// <summary>Weekday sets stored as bit flags: bit <c>1 &lt;&lt; (int)DayOfWeek</c>; 0 means none.</summary>
public static class Weekdays
{
    /// <summary>Monday first, the order weekdays are listed in.</summary>
    public static readonly IReadOnlyList<DayOfWeek> MondayFirst =
    [
        DayOfWeek.Monday,
        DayOfWeek.Tuesday,
        DayOfWeek.Wednesday,
        DayOfWeek.Thursday,
        DayOfWeek.Friday,
        DayOfWeek.Saturday,
        DayOfWeek.Sunday,
    ];

    public static int ToMask(IEnumerable<DayOfWeek> days) =>
        days.Aggregate(0, (mask, day) => mask | Bit(day));

    public static bool Contains(int mask, DayOfWeek day) => (mask & Bit(day)) != 0;

    public static IReadOnlyList<DayOfWeek> FromMask(int mask) =>
        MondayFirst.Where(day => Contains(mask, day)).ToList();

    private static int Bit(DayOfWeek day) => 1 << (int)day;
}
