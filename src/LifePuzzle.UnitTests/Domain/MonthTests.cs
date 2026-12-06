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

    [Fact]
    public void Create_StartsNewAndNotSettled()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A]);

        Assert.Equal(MonthStatus.New, month.Status);
        Assert.Null(month.SettledAtUtc);
        Assert.Null(month.CopiedFromMonthId);
        Assert.False(month.IsSettled);
    }

    [Fact]
    public void Create_WithCopiedFromMonthId_RemembersTheSource()
    {
        var source = Guid.NewGuid();

        var month = Month.Create(Guid.NewGuid(), 2027, 1, 8000m, [A], source);

        Assert.Equal(source, month.CopiedFromMonthId);
        Assert.Equal(MonthStatus.New, month.Status);
    }

    [Fact]
    public void MarkEdited_NewMonth_BecomesOpen()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A]);

        month.MarkEdited();

        Assert.Equal(MonthStatus.Open, month.Status);
    }

    [Fact]
    public void MarkEdited_OpenMonth_StaysOpen()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A]);
        month.MarkEdited();

        month.MarkEdited();

        Assert.Equal(MonthStatus.Open, month.Status);
    }

    [Fact]
    public void Update_DoesNotChangeStatusByItself()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A]);

        month.Update(1m, [A]);

        Assert.Equal(MonthStatus.New, month.Status);
    }

    [Fact]
    public void Settle_SetsStatusAndTimestamp()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A]);
        var now = DateTimeOffset.UtcNow;

        month.Settle(now);

        Assert.Equal(MonthStatus.Settled, month.Status);
        Assert.Equal(MicrosecondPrecision(now), month.SettledAtUtc);
        Assert.True(month.IsSettled);
    }

    [Fact]
    public void Settle_AlreadySettled_KeepsTheFirstTimestamp()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A]);
        var first = DateTimeOffset.UtcNow;
        month.Settle(first);

        month.Settle(first.AddHours(1));

        Assert.Equal(MicrosecondPrecision(first), month.SettledAtUtc);
    }

    private static DateTimeOffset MicrosecondPrecision(DateTimeOffset value) =>
        new(value.Ticks - value.Ticks % TimeSpan.TicksPerMicrosecond, value.Offset);

    [Fact]
    public void Reopen_SettledMonth_BecomesOpenAndClearsTimestamp()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A]);
        month.Settle(DateTimeOffset.UtcNow);

        month.Reopen();

        Assert.Equal(MonthStatus.Open, month.Status);
        Assert.Null(month.SettledAtUtc);
    }

    [Fact]
    public void Reopen_OpenMonth_StaysOpen()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A]);
        month.MarkEdited();

        month.Reopen();

        Assert.Equal(MonthStatus.Open, month.Status);
    }

    [Fact]
    public void Update_SettledMonth_ThrowsAndChangesNothing()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A, B]);
        month.Settle(DateTimeOffset.UtcNow);

        Assert.Throws<DomainException>(() => month.Update(1m, [C]));

        Assert.Equal(8000m, month.FoodBudget);
        Assert.Equal([A, B], month.ParticipantIds);
    }

    [Fact]
    public void MarkEdited_SettledMonth_Throws()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A]);
        month.Settle(DateTimeOffset.UtcNow);

        Assert.Throws<DomainException>(() => month.MarkEdited());
    }

    [Fact]
    public void Update_AfterReopen_Works()
    {
        var month = Month.Create(Guid.NewGuid(), 2026, 12, 8000m, [A]);
        month.Settle(DateTimeOffset.UtcNow);
        month.Reopen();

        month.Update(1m, [B]);

        Assert.Equal(1m, month.FoodBudget);
    }
}
