using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Exceptions;

namespace LifePuzzle.UnitTests.Domain;

public class MonthEntryTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveAmount_Throws(decimal amount)
    {
        Assert.Throws<DomainException>(() =>
            MonthEntry.Create(Guid.NewGuid(), EntryKind.Income, Guid.NewGuid(), "Salary", amount));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankDescription_Throws(string description)
    {
        Assert.Throws<DomainException>(() =>
            MonthEntry.Create(Guid.NewGuid(), EntryKind.Expense, Guid.NewGuid(), description, 10m));
    }

    [Fact]
    public void Create_WithTooLongDescription_Throws()
    {
        Assert.Throws<DomainException>(() =>
            MonthEntry.Create(Guid.NewGuid(), EntryKind.Expense, Guid.NewGuid(), new string('a', MonthEntry.MaxDescriptionLength + 1), 10m));
    }

    [Fact]
    public void Update_ChangesMemberDescriptionAndAmount()
    {
        var monthId = Guid.NewGuid();
        var newMemberId = Guid.NewGuid();
        var entry = MonthEntry.Create(monthId, EntryKind.Expense, Guid.NewGuid(), "Rent", 12000m);

        entry.Update(newMemberId, " Rent split ", 6000m);

        Assert.Equal(newMemberId, entry.MemberId);
        Assert.Equal("Rent split", entry.Description);
        Assert.Equal(6000m, entry.Amount);
        Assert.Equal(EntryKind.Expense, entry.Kind);
        Assert.Equal(monthId, entry.MonthId);
    }
}
