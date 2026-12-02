using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetMonthSettlement;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Settlements;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Queries;

public class GetMonthSettlementQueryTests
{
    [Fact]
    public async Task ExecuteAsync_TwoParticipants_ReturnsTransferWithNames()
    {
        var householdId = Guid.NewGuid();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var month = Month.Create(householdId, 2026, 12, 8000m, [a, b]);
        var monthRepository = new Mock<IMonthRepository>();
        var entryRepository = new Mock<IMonthEntryRepository>();
        var memberRepository = new Mock<IMemberRepository>();
        monthRepository.Setup(r => r.GetAsync(householdId, month.Id, It.IsAny<CancellationToken>())).ReturnsAsync(month);
        entryRepository.Setup(r => r.GetByMonthAsync(month.Id, It.IsAny<CancellationToken>())).ReturnsAsync(
        [
            MonthEntry.Create(month.Id, EntryKind.Income, a, "Salary", 30000m),
            MonthEntry.Create(month.Id, EntryKind.Income, b, "Salary", 20000m),
        ]);
        memberRepository.Setup(r => r.GetNamesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string> { [a] = "A", [b] = "B" });
        var query = new GetMonthSettlementQuery(
            monthRepository.Object,
            new MonthSettlementLoader(entryRepository.Object, memberRepository.Object));

        var result = await query.ExecuteAsync(new MonthKey(householdId, month.Id), CancellationToken.None);

        var transfer = Assert.Single(result.Value.Transfers);
        Assert.Equal(a, transfer.FromMemberId);
        Assert.Equal(b, transfer.ToMemberId);
        Assert.Equal(5000m, transfer.Amount);
        Assert.Equal("A", result.Value.Members[0].Name);
        Assert.Equal(4000m, result.Value.Members[0].FoodAccountTransfer);
    }

    [Fact]
    public async Task ExecuteAsync_MonthMissing_ReturnsNotFound()
    {
        var query = new GetMonthSettlementQuery(
            new Mock<IMonthRepository>().Object,
            new Mock<IMonthSettlementLoader>().Object);

        var result = await query.ExecuteAsync(new MonthKey(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("Month.NotFound", result.Error!.Code);
    }
}
