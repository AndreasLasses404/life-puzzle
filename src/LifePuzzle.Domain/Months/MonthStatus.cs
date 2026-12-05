namespace LifePuzzle.Domain.Months;

public enum MonthStatus
{
    /// <summary>Created, nothing edited yet.</summary>
    New = 1,

    /// <summary>The month's data has been edited and the month is not settled.</summary>
    Open = 2,

    /// <summary>All of the month's payments are done; the month is locked until it is reopened.</summary>
    Settled = 3,
}
