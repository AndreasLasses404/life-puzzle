using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Settlements;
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

    public async Task<IReadOnlyDictionary<Guid, SettlementResponse>> LoadManyAsync(
        IReadOnlyList<Month> months,
        CancellationToken cancellationToken)
    {
        if (months.Count == 0)
        {
            return new Dictionary<Guid, SettlementResponse>();
        }

        var entries = await entryRepository.GetByMonthsAsync(months.Select(m => m.Id).ToList(), cancellationToken);
        var names = await memberRepository.GetNamesAsync(
            months.SelectMany(m => m.ParticipantIds).Distinct().ToList(),
            cancellationToken);
        var entriesByMonth = entries.ToLookup(e => e.MonthId);

        return months.ToDictionary(
            m => m.Id,
            m => SettlementCalculator
                .Calculate(m.FoodBudget, SettlementMapping.ToLedgers(m, entriesByMonth[m.Id].ToList()))
                .ToResponse(names));
    }
}
