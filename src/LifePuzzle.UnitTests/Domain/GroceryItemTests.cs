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

    [Fact]
    public void Update_WithPantryLink_LinksAndWithoutUnlinks()
    {
        var pantryItemId = Guid.NewGuid();
        var item = GroceryItem.Create(Guid.NewGuid(), "Milk", null, pantryLink: new PantryLink(pantryItemId, 2m));

        Assert.Equal((pantryItemId, 2m), (item.PantryItemId, item.PantryQuantity));

        item.Update("Milk", null, isChecked: true);

        Assert.Null(item.PantryItemId);
        Assert.Null(item.PantryQuantity);
    }

    [Fact]
    public void Create_WithCategory_LinksItAndWithoutLeavesNull()
    {
        var listId = Guid.NewGuid();
        var dairy = GroceryCategory.Create(listId, "Dairy", 0);

        var withCategory = GroceryItem.Create(listId, "Milk", null, dairy);
        var without = GroceryItem.Create(listId, "Candles", null);

        Assert.Equal(dairy.Id, withCategory.CategoryId);
        Assert.Same(dairy, withCategory.Category);
        Assert.Null(without.CategoryId);
        Assert.Null(without.Category);
    }

    [Fact]
    public void Update_ChangesCategoryAndWithoutClearsIt()
    {
        var listId = Guid.NewGuid();
        var dairy = GroceryCategory.Create(listId, "Dairy", 0);
        var item = GroceryItem.Create(listId, "Milk", null);

        item.Update("Milk", null, isChecked: false, dairy);
        Assert.Equal(dairy.Id, item.CategoryId);

        item.Update("Milk", null, isChecked: false);
        Assert.Null(item.CategoryId);
        Assert.Null(item.Category);
    }

    [Fact]
    public void Create_WithCategoryOfAnotherList_Throws()
    {
        var category = GroceryCategory.Create(Guid.NewGuid(), "Dairy", 0);

        Assert.Throws<DomainException>(() => GroceryItem.Create(Guid.NewGuid(), "Milk", null, category));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.0001")]
    public void PantryLink_WithInvalidQuantity_Throws(string quantity)
    {
        Assert.Throws<DomainException>(() => new PantryLink(Guid.NewGuid(), decimal.Parse(quantity, System.Globalization.CultureInfo.InvariantCulture)));
    }
}
