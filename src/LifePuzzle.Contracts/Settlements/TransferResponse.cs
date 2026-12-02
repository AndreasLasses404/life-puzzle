namespace LifePuzzle.Contracts.Settlements;

public sealed record TransferResponse(Guid FromMemberId, Guid ToMemberId, decimal Amount);
