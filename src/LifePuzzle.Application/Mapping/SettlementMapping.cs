using LifePuzzle.Contracts.Settlements;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Months;
using LifePuzzle.Domain.Settlements;

namespace LifePuzzle.Application.Mapping;

public static class SettlementMapping
{
    /// <summary>The one place a month's entries become per-participant ledgers, in participant order.</summary>
    public static IReadOnlyList<ParticipantLedger> ToLedgers(Month month, IReadOnlyList<MonthEntry> entries) =>
        month.ParticipantIds
            .Select(memberId => new ParticipantLedger(
                memberId,
                entries.Where(e => e.MemberId == memberId && e.Kind == EntryKind.Income).Sum(e => e.Amount),
                entries.Where(e => e.MemberId == memberId && e.Kind == EntryKind.Expense).Sum(e => e.Amount)))
            .ToList();

    public static SettlementResponse ToResponse(this Settlement settlement, IReadOnlyDictionary<Guid, string> names) =>
        new(
            settlement.FoodSharePerMember,
            settlement.Members
                .Select(m => new MemberSettlementResponse(
                    m.MemberId,
                    names.GetValueOrDefault(m.MemberId, string.Empty),
                    m.TotalIncome,
                    m.TotalExpenses,
                    m.FoodAccountTransfer,
                    m.LeftOver,
                    m.LeftOverAfterTransfers))
                .ToList(),
            settlement.Transfers
                .Select(t => new TransferResponse(t.FromMemberId, t.ToMemberId, t.Amount))
                .ToList());
}
