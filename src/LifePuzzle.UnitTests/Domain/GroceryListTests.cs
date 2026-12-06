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
    public void Create_HasNoShopper()
    {
        Assert.Null(GroceryList.Create(Guid.NewGuid(), "Weekly").ShopperMemberId);
    }

    [Fact]
    public void SetShopper_SetsAndClears()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");
        var memberId = Guid.NewGuid();

        list.SetShopper(memberId);
        Assert.Equal(memberId, list.ShopperMemberId);

        list.SetShopper(null);
        Assert.Null(list.ShopperMemberId);
    }

    [Fact]
    public void Rename_LeavesShopperUnchanged()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");
        var memberId = Guid.NewGuid();
        list.SetShopper(memberId);

        list.Rename("Party");

        Assert.Equal(memberId, list.ShopperMemberId);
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
