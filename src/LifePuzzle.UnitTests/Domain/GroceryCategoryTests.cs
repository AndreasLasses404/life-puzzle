using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.UnitTests.Domain;

public class GroceryCategoryTests
{
    [Fact]
    public void Create_TrimsNameAndNormalizesItForComparison()
    {
        var listId = Guid.NewGuid();

        var category = GroceryCategory.Create(listId, "  Meat & fish ", 3);

        Assert.Equal("Meat & fish", category.Name);
        Assert.Equal("MEAT & FISH", category.NormalizedName);
        Assert.Equal(listId, category.GroceryListId);
        Assert.Equal(3, category.Position);
        Assert.NotEqual(Guid.Empty, category.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Create_WithBlankName_Throws(string? name)
    {
        Assert.Throws<DomainException>(() => GroceryCategory.Create(Guid.NewGuid(), name!, 0));
    }

    [Fact]
    public void Create_WithNameOverTheLimit_Throws()
    {
        Assert.Throws<DomainException>(() => GroceryCategory.Create(Guid.NewGuid(), new string('a', GroceryCategory.MaxNameLength + 1), 0));
        Assert.Equal(GroceryCategory.MaxNameLength, GroceryCategory.Create(Guid.NewGuid(), new string('a', GroceryCategory.MaxNameLength), 0).Name.Length);
    }

    [Fact]
    public void Normalize_IgnoresCaseAndSurroundingWhitespace()
    {
        Assert.Equal(GroceryCategory.Normalize("dairy"), GroceryCategory.Normalize("  DAIRY "));
    }

    [Fact]
    public void MoveTo_NegativePosition_Throws()
    {
        var category = GroceryCategory.Create(Guid.NewGuid(), "Dairy", 0);

        category.MoveTo(4);
        Assert.Equal(4, category.Position);
        Assert.Throws<DomainException>(() => category.MoveTo(-1));
    }
}
