namespace LifePuzzle.Contracts.Settlements;

public sealed record MemberSettlementResponse(
    Guid MemberId,
    string Name,
    decimal TotalIncome,
    decimal TotalExpenses,
    decimal FoodAccountTransfer,
    decimal LeftOver,
    decimal LeftOverAfterTransfers);
