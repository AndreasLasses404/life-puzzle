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

    public IReadOnlyCollection<MonthParticipant> Participants => _participants.AsReadOnly();

    public IReadOnlyCollection<Guid> ParticipantIds => _participants.Select(p => p.MemberId).ToList().AsReadOnly();

    private Month(Guid id, Guid householdId, int year, int monthNumber)
        : base(id)
    {
        HouseholdId = householdId;
        Year = year;
        MonthNumber = monthNumber;
    }

    // EF Core materialization.
    private Month()
    {
    }

    public static Month Create(Guid householdId, int year, int monthNumber, decimal foodBudget, IEnumerable<Guid> participantIds)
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
        return month;
    }

    public void Update(decimal foodBudget, IEnumerable<Guid> participantIds)
    {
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
}
