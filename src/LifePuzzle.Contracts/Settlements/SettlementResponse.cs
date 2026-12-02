namespace LifePuzzle.Contracts.Settlements;

public sealed record SettlementResponse(
    decimal FoodSharePerMember,
    IReadOnlyList<MemberSettlementResponse> Members,
    IReadOnlyList<TransferResponse> Transfers);
