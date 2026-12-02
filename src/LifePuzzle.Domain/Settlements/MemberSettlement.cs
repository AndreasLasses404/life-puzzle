namespace LifePuzzle.Domain.Settlements;

public sealed record MemberSettlement(
    Guid MemberId,
    decimal TotalIncome,
    decimal TotalExpenses,
    decimal FoodAccountTransfer,
    decimal LeftOver,
    decimal LeftOverAfterTransfers);
