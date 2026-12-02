namespace LifePuzzle.Domain.Settlements;

public sealed record Transfer(Guid FromMemberId, Guid ToMemberId, decimal Amount);
