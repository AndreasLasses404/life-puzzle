using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Queries.GetMonths;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Settlements;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Queries;

public class GetMonthsQueryTests
{
    private readonly Mock<IHouseholdRepository> _households = new();
    private readonly Mock<IMonthRepository> _months = new();
    private readonly Mock<IMonthEntryRepository> _entries = new();
    private readonly Mock<IMemberRepository> _members = new();

    private GetMonthsQuery CreateQuery() =>
        new(_households.Object, _months.Object, new MonthSettlementLoader(_entries.Object, _members.Object));

    [Fact]
    public async Task ExecuteAsync_PageOfTwoMonths_EachMonthGetsItsOwnSettlement()
    {
        var householdId = Guid.NewGuid();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var december = Month.Create(householdId, 2026, 12, 8000m, [a, b]);
        var november = Month.Create(householdId, 2026, 11, 0m, [a, b]);
        _households.Setup(r => r.ExistsAsync(householdId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _months.Setup(r => r.GetPagedAsync(householdId, 0, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<Month>)[december, november], 2));
        _entries.Setup(r => r.GetByMonthsAsync(
                It.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2 && ids.Contains(december.Id) && ids.Contains(november.Id)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                MonthEntry.Create(november.Id, EntryKind.Income, a, "Salary", 1000m),
                MonthEntry.Create(december.Id, EntryKind.Income, a, "Salary", 30000m),
                MonthEntry.Create(december.Id, EntryKind.Income, b, "Salary", 20000m),
            ]);
        _members.Setup(r => r.GetNamesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string> { [a] = "A", [b] = "B" });

        var result = await CreateQuery().ExecuteAsync(
            new GetMonthsRequest(householdId, new PagedRequest(1, 20)),
            CancellationToken.None);

        Assert.Equal(2, result.Value.TotalCount);
        var decemberItem = result.Value.Items[0];
        Assert.Equal(december.Id, decemberItem.Id);
        Assert.Equal(4000m, decemberItem.Settlement.FoodSharePerMember);
        Assert.Equal(5000m, Assert.Single(decemberItem.Settlement.Transfers).Amount);
        Assert.Equal("A", decemberItem.Settlement.Members[0].Name);
        var novemberItem = result.Value.Items[1];
        Assert.Equal(november.Id, novemberItem.Id);
        Assert.Equal(0m, novemberItem.Settlement.FoodSharePerMember);
        Assert.Equal(500m, Assert.Single(novemberItem.Settlement.Transfers).Amount);

        _entries.Verify(r => r.GetByMonthsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
        _entries.Verify(r => r.GetByMonthAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _members.Verify(r => r.GetNamesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_EmptyPage_SkipsEntryAndNameQueries()
    {
        var householdId = Guid.NewGuid();
        _households.Setup(r => r.ExistsAsync(householdId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _months.Setup(r => r.GetPagedAsync(householdId, 0, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<Month>)[], 0));

        var result = await CreateQuery().ExecuteAsync(
            new GetMonthsRequest(householdId, new PagedRequest(1, 20)),
            CancellationToken.None);

        Assert.Empty(result.Value.Items);
        _entries.Verify(r => r.GetByMonthsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
        _members.Verify(r => r.GetNamesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_HouseholdMissing_ReturnsNotFound()
    {
        var householdId = Guid.NewGuid();
        _households.Setup(r => r.ExistsAsync(householdId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateQuery().ExecuteAsync(
            new GetMonthsRequest(householdId, new PagedRequest(1, 20)),
            CancellationToken.None);

        Assert.Equal(HouseholdErrors.NotFound(householdId).Code, result.Error!.Code);
    }
}
