using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.UnitTests.Domain;

public class GroceryListTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankName_Throws(string name)
    {
        Assert.Throws<DomainException>(() => GroceryList.Create(Guid.NewGuid(), name));
    }

    [Fact]
    public void Create_WithTooLongName_Throws()
    {
        Assert.Throws<DomainException>(() =>
            GroceryList.Create(Guid.NewGuid(), new string('a', GroceryList.MaxNameLength + 1)));
    }

    [Fact]
    public void Rename_TrimsName()
    {
        var householdId = Guid.NewGuid();
        var list = GroceryList.Create(householdId, "Weekly");

        list.Rename("  Party  ");

        Assert.Equal("Party", list.Name);
        Assert.Equal(householdId, list.HouseholdId);
    }
}
