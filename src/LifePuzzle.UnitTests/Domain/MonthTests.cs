using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.Months;

namespace LifePuzzle.UnitTests.Domain;

public class MonthTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();

    [Fact]
    public void Create_WithValidInput_SetsFields()
    {
        var householdId = Guid.NewGuid();

        var month = Month.Create(householdId, 2026, 12, 8000m, [A, B]);

        Assert.Equal(householdId, month.HouseholdId);
        Assert.Equal(2026, month.Year);
        Assert.Equal(12, month.MonthNumber);
        Assert.Equal(8000m, month.FoodBudget);
        Assert.Equal([A, B], month.ParticipantIds);
    }

    [Fact]
    public void Create_WithDuplicateParticipantIds_Deduplicates()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 0m, [A, A, B]);

        Assert.Equal(2, month.ParticipantIds.Count);
    }

    [Fact]
    public void Create_WithNoParticipants_Throws()
    {
        Assert.Throws<DomainException>(() => Month.Create(Guid.NewGuid(), 2026, 12, 0m, []));
    }

    [Theory]
    [InlineData(1999, 1, 0)]
    [InlineData(2101, 1, 0)]
    [InlineData(2026, 0, 0)]
    [InlineData(2026, 13, 0)]
    [InlineData(2026, 1, -1)]
    public void Create_WithOutOfRangeValues_Throws(int year, int monthNumber, decimal foodBudget)
    {
        Assert.Throws<DomainException>(() => Month.Create(Guid.NewGuid(), year, monthNumber, foodBudget, [A]));
    }

    [Fact]
    public void Update_ReplacesFoodBudgetAndParticipants()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A, B]);

        month.Update(5000m, [C]);

        Assert.Equal(5000m, month.FoodBudget);
        Assert.Equal([C], month.ParticipantIds);
    }

    [Fact]
    public void Update_WithNoParticipants_Throws()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A]);

        Assert.Throws<DomainException>(() => month.Update(0m, []));
    }
}
