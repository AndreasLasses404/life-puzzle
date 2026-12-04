using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.UnitTests.Domain;

public class GroceryItemTests
{
    [Fact]
    public void Create_StartsUnchecked()
    {
        var item = GroceryItem.Create(Guid.NewGuid(), "Milk", "2 l");

        Assert.False(item.IsChecked);
        Assert.Equal("Milk", item.Name);
        Assert.Equal("2 l", item.Quantity);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankName_Throws(string name)
    {
        Assert.Throws<DomainException>(() => GroceryItem.Create(Guid.NewGuid(), name, null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_WithBlankQuantity_StoresNull(string? quantity)
    {
        var item = GroceryItem.Create(Guid.NewGuid(), "Bread", quantity);

        Assert.Null(item.Quantity);
    }

    [Fact]
    public void Create_WithTooLongQuantity_Throws()
    {
        Assert.Throws<DomainException>(() =>
            GroceryItem.Create(Guid.NewGuid(), "Bread", new string('1', GroceryItem.MaxQuantityLength + 1)));
    }

    [Fact]
    public void Update_ChangesNameQuantityAndChecked()
    {
        var listId = Guid.NewGuid();
        var item = GroceryItem.Create(listId, "Milk", null);

        item.Update(" Oat milk ", " 1 l ", isChecked: true);

        Assert.Equal("Oat milk", item.Name);
        Assert.Equal("1 l", item.Quantity);
        Assert.True(item.IsChecked);
        Assert.Equal(listId, item.GroceryListId);
    }
}
