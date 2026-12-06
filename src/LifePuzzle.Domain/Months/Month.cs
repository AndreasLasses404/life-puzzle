using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Exceptions;

namespace LifePuzzle.Domain.Months;

public sealed class Month : AuditableEntity
{
    public const int MinYear = 2000;
    public const int MaxYear = 2100;

    private readonly List<MonthParticipant> _participants = [];

    public Guid HouseholdId { get; private set; }

    public int Year { get; private set; }

    public int MonthNumber { get; private set; }

    public decimal FoodBudget { get; private set; }

    public MonthStatus Status { get; private set; }

    /// <summary>When the month was settled; null unless <see cref="Status"/> is <see cref="MonthStatus.Settled"/>.</summary>
    public DateTimeOffset? SettledAtUtc { get; private set; }

    /// <summary>The month this one was copied from, if it was created by copying; cleared when that month is deleted.</summary>
    public Guid? CopiedFromMonthId { get; private set; }

    public bool IsSettled => Status == MonthStatus.Settled;

    public IReadOnlyCollection<MonthParticipant> Participants => _participants.AsReadOnly();

    public IReadOnlyCollection<Guid> ParticipantIds => _participants.Select(p => p.MemberId).ToList().AsReadOnly();

    private Month(Guid id, Guid householdId, int year, int monthNumber)
        : base(id)
    {
        HouseholdId = householdId;
        Year = year;
        MonthNumber = monthNumber;
        Status = MonthStatus.New;
    }

    // EF Core materialization.
    private Month()
    {
    }

    public static Month Create(Guid householdId, int year, int monthNumber, decimal foodBudget, IEnumerable<Guid> participantIds, Guid? copiedFromMonthId = null)
    {
        if (year is < MinYear or > MaxYear)
        {
            throw new DomainException($"Year must be between {MinYear} and {MaxYear}.");
        }

        if (monthNumber is < 1 or > 12)
        {
            throw new DomainException("Month must be between 1 and 12.");
        }

        var month = new Month(Guid.NewGuid(), householdId, year, monthNumber);
        month.Update(foodBudget, participantIds);
        month.CopiedFromMonthId = copiedFromMonthId;
        return month;
    }

    public void Update(decimal foodBudget, IEnumerable<Guid> participantIds)
    {
        EnsureNotSettled();

        if (foodBudget < 0)
        {
            throw new DomainException("Food budget cannot be negative.");
        }

        var distinctIds = participantIds.Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            throw new DomainException("A month must have at least one participant.");
        }

        FoodBudget = foodBudget;

        // Keep unchanged participants so EF Core only deletes/inserts the actual differences.
        _participants.RemoveAll(p => !distinctIds.Contains(p.MemberId));
        foreach (var memberId in distinctIds.Where(id => _participants.All(p => p.MemberId != id)))
        {
            _participants.Add(new MonthParticipant(memberId));
        }
    }

    /// <summary>
    /// Records that the month's data (or its incomes or expenses) was changed: a New month becomes Open.
    /// </summary>
    public void MarkEdited()
    {
        EnsureNotSettled();
        if (Status == MonthStatus.New)
        {
            Status = MonthStatus.Open;
        }
    }

    /// <summary>Marks all the month's payments as done and locks it. Does nothing if it is already settled.</summary>
    public void Settle(DateTimeOffset settledAtUtc)
    {
        if (IsSettled)
        {
            return;
        }

        Status = MonthStatus.Settled;
        SettledAtUtc = new DateTimeOffset(
            settledAtUtc.Ticks - settledAtUtc.Ticks % TimeSpan.TicksPerMicrosecond,
            settledAtUtc.Offset);
    }

    /// <summary>Unlocks the month. A New or Settled month becomes Open; an Open month is unchanged.</summary>
    public void Reopen()
    {
        if (Status == MonthStatus.Open)
        {
            return;
        }

        Status = MonthStatus.Open;
        SettledAtUtc = null;
    }

    private void EnsureNotSettled()
    {
        if (IsSettled)
        {
            throw new DomainException("A settled month cannot be changed; reopen it first.");
        }
    }
}
