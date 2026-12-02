using LifePuzzle.Domain.Exceptions;

namespace LifePuzzle.Domain.Settlements;

/// <summary>
/// Calculates the member-to-member transfers that leave every participant of a month with the same
/// amount after their own expenses and an equal share of the food budget (paid into a joint food account).
/// Works on exact decimals and rounds only the reported figures to cents.
/// </summary>
public static class SettlementCalculator
{
    // Balances below half a cent are considered settled; avoids emitting 0.00 transfers from
    // the residue of non-terminating divisions.
    private const decimal SettledThreshold = 0.005m;

    public static Settlement Calculate(decimal foodBudget, IReadOnlyList<ParticipantLedger> participants)
    {
        if (participants.Count == 0)
        {
            throw new DomainException("A settlement needs at least one participant.");
        }

        var foodShare = foodBudget / participants.Count;
        var leftOvers = participants.Select(p => p.TotalIncome - p.TotalExpenses - foodShare).ToArray();
        var target = leftOvers.Sum() / participants.Count;

        var transfers = CalculateTransfers(participants, leftOvers.Select(l => l - target).ToArray());

        var members = participants
            .Select((p, i) =>
            {
                var sent = transfers.Where(t => t.FromMemberId == p.MemberId).Sum(t => t.Amount);
                var received = transfers.Where(t => t.ToMemberId == p.MemberId).Sum(t => t.Amount);
                var leftOver = Round(leftOvers[i]);

                return new MemberSettlement(
                    p.MemberId,
                    p.TotalIncome,
                    p.TotalExpenses,
                    Round(foodShare),
                    leftOver,
                    leftOver - sent + received);
            })
            .ToList();

        return new Settlement(Round(foodShare), members, transfers);
    }

    // Greedy: repeatedly let the member who owes the most pay the member who is owed the most.
    // Each step settles at least one member, so there are at most n − 1 transfers.
    private static List<Transfer> CalculateTransfers(IReadOnlyList<ParticipantLedger> participants, decimal[] balances)
    {
        var transfers = new List<Transfer>();

        while (true)
        {
            var payer = IndexOfExtreme(participants, balances, largest: true);
            var receiver = IndexOfExtreme(participants, balances, largest: false);

            if (balances[payer] < SettledThreshold || balances[receiver] > -SettledThreshold)
            {
                return transfers;
            }

            var amount = Math.Min(balances[payer], -balances[receiver]);
            transfers.Add(new Transfer(participants[payer].MemberId, participants[receiver].MemberId, Round(amount)));
            balances[payer] -= amount;
            balances[receiver] += amount;
        }
    }

    // Ties are broken by the lowest member id so results are deterministic.
    private static int IndexOfExtreme(IReadOnlyList<ParticipantLedger> participants, decimal[] balances, bool largest)
    {
        var best = 0;
        for (var i = 1; i < balances.Length; i++)
        {
            var comparison = balances[i].CompareTo(balances[best]);
            var better = largest ? comparison > 0 : comparison < 0;
            var tieWins = comparison == 0 && participants[i].MemberId.CompareTo(participants[best].MemberId) < 0;
            if (better || tieWins)
            {
                best = i;
            }
        }

        return best;
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
