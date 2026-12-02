namespace LifePuzzle.Domain.Settlements;

public sealed record ParticipantLedger(Guid MemberId, decimal TotalIncome, decimal TotalExpenses);
