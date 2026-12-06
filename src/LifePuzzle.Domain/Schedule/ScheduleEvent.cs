using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.Months;

namespace LifePuzzle.Domain.Schedule;

/// <summary>
/// A calendar event for one member or the whole household. Times are floating wall-clock local date-times: no time
/// zone is stored and nothing is converted to UTC. It may repeat weekly on chosen weekdays.
/// </summary>
public sealed class ScheduleEvent : AuditableEntity
{
    public const int MaxTitleLength = 200;
    public const int MinYear = Month.MinYear;
    public const int MaxYear = Month.MaxYear;

    /// <summary>A repeating occurrence may not last longer than this.</summary>
    public static readonly TimeSpan MaxRecurringDuration = TimeSpan.FromHours(24);

    public Guid HouseholdId { get; private set; }

    public string Title { get; private set; }

    /// <summary>The member the event is for; null means the whole household.</summary>
    public Guid? MemberId { get; private set; }

    /// <summary>The member who created it; null once that member is deleted. Never changes on update.</summary>
    public Guid? CreatedByMemberId { get; private set; }

    /// <summary>Wall-clock local start; <see cref="DateTimeKind.Unspecified"/>.</summary>
    public DateTime Start { get; private set; }

    /// <summary>Wall-clock local end, exclusive; always after <see cref="Start"/>.</summary>
    public DateTime End { get; private set; }

    /// <summary>All-day events start and end at 00:00; the end is exclusive.</summary>
    public bool IsAllDay { get; private set; }

    /// <summary>The weekdays a weekly event repeats on, as bit flags (see <see cref="Weekdays"/>); 0 for a one-off.</summary>
    public int RepeatDaysMask { get; private set; }

    /// <summary>Last date (inclusive) a weekly event occurs on; null means no end.</summary>
    public DateOnly? RepeatUntil { get; private set; }

    public IReadOnlyList<DayOfWeek> RepeatDays => Weekdays.FromMask(RepeatDaysMask);

    public bool IsRecurring => RepeatDaysMask != 0;

    private ScheduleEvent(Guid id, Guid householdId, Guid? createdByMemberId)
        : base(id)
    {
        HouseholdId = householdId;
        CreatedByMemberId = createdByMemberId;
        Title = string.Empty;
    }

    // EF Core materialization.
    private ScheduleEvent()
    {
        Title = string.Empty;
    }

    public static ScheduleEvent Create(
        Guid householdId,
        string title,
        Guid? memberId,
        Guid? createdByMemberId,
        DateTime start,
        DateTime end,
        bool isAllDay,
        IReadOnlyCollection<DayOfWeek> repeatDays,
        DateOnly? repeatUntil)
    {
        var scheduleEvent = new ScheduleEvent(Guid.NewGuid(), householdId, createdByMemberId);
        scheduleEvent.Update(title, memberId, start, end, isAllDay, repeatDays, repeatUntil);
        return scheduleEvent;
    }

    /// <summary>Replaces everything but the household and who created the event.</summary>
    public void Update(
        string title,
        Guid? memberId,
        DateTime start,
        DateTime end,
        bool isAllDay,
        IReadOnlyCollection<DayOfWeek> repeatDays,
        DateOnly? repeatUntil)
    {
        var validTitle = Guard.RequiredText(title, MaxTitleLength, "Title");
        ValidateTime(start, "Start");
        ValidateTime(end, "End");

        if (end <= start)
        {
            throw new DomainException("End must be after start.");
        }

        if (isAllDay && (start.TimeOfDay != TimeSpan.Zero || end.TimeOfDay != TimeSpan.Zero))
        {
            throw new DomainException("An all-day event must start and end at 00:00.");
        }

        var distinctDays = repeatDays.Distinct().ToList();
        if (distinctDays.Count != repeatDays.Count || distinctDays.Any(day => !Enum.IsDefined(day)))
        {
            throw new DomainException("Repeat days must be distinct weekdays.");
        }

        if (distinctDays.Count == 0)
        {
            if (repeatUntil is not null)
            {
                throw new DomainException("Repeat until needs at least one repeat day.");
            }
        }
        else
        {
            if (end - start > MaxRecurringDuration)
            {
                throw new DomainException("A repeating event cannot last longer than 24 hours.");
            }

            if (!distinctDays.Contains(start.DayOfWeek))
            {
                throw new DomainException("Repeat days must include the weekday of the start.");
            }

            if (repeatUntil is { } until)
            {
                if (until.Year is < MinYear or > MaxYear)
                {
                    throw new DomainException($"Repeat until must be in the years {MinYear}-{MaxYear}.");
                }

                if (until < DateOnly.FromDateTime(start))
                {
                    throw new DomainException("Repeat until cannot be before the start date.");
                }
            }
        }

        Title = validTitle;
        MemberId = memberId;
        Start = start;
        End = end;
        IsAllDay = isAllDay;
        RepeatDaysMask = Weekdays.ToMask(distinctDays);
        RepeatUntil = distinctDays.Count == 0 ? null : repeatUntil;
    }

    private static void ValidateTime(DateTime value, string fieldName)
    {
        if (value.Kind != DateTimeKind.Unspecified)
        {
            throw new DomainException($"{fieldName} must be a local date-time without an offset.");
        }

        if (value.Year is < MinYear or > MaxYear)
        {
            throw new DomainException($"{fieldName} must be in the years {MinYear}-{MaxYear}.");
        }
    }
}
