namespace LifePuzzle.Domain.Settlements;

public sealed record Settlement(
    decimal FoodSharePerMember,
    IReadOnlyList<MemberSettlement> Members,
    IReadOnlyList<Transfer> Transfers);
