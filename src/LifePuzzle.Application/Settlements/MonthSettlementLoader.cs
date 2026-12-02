using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Months;
using LifePuzzle.Domain.Settlements;

namespace LifePuzzle.Application.Settlements;

public sealed class MonthSettlementLoader(IMonthEntryRepository entryRepository, IMemberRepository memberRepository)
    : IMonthSettlementLoader
{
    public async Task<MonthSettlement> LoadAsync(Month month, CancellationToken cancellationToken)
    {
        var entries = await entryRepository.GetByMonthAsync(month.Id, cancellationToken);
        var names = await memberRepository.GetNamesAsync(month.ParticipantIds, cancellationToken);
        var settlement = SettlementCalculator
            .Calculate(month.FoodBudget, SettlementMapping.ToLedgers(month, entries))
            .ToResponse(names);

        return new MonthSettlement(entries, settlement);
    }
}
