namespace LifePuzzle.Domain.Months;

/// <summary>
/// A member taking part in a month's settlement. Owned by <see cref="Month"/>.
/// </summary>
public sealed class MonthParticipant
{
    public Guid MemberId { get; private set; }

    public MonthParticipant(Guid memberId)
    {
        MemberId = memberId;
    }

    // EF Core materialization.
    private MonthParticipant()
    {
    }
}
