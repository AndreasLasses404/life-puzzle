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
    public void Rename_TrimsAndNormalisesTheNameAndKeepsTheRest()
    {
        var listId = Guid.NewGuid();
        var category = GroceryCategory.Create(listId, "Dairy", 3);
        var id = category.Id;

        category.Rename("  Fish & meat ");

        Assert.Equal("Fish & meat", category.Name);
        Assert.Equal(GroceryCategory.Normalize("fish & meat"), category.NormalizedName);
        Assert.Equal((id, listId, 3), (category.Id, category.GroceryListId, category.Position));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rename_BlankName_ThrowsAndKeepsTheName(string? name)
    {
        var category = GroceryCategory.Create(Guid.NewGuid(), "Dairy", 0);

        Assert.Throws<DomainException>(() => category.Rename(name!));
        Assert.Equal(("Dairy", GroceryCategory.Normalize("Dairy")), (category.Name, category.NormalizedName));
    }

    [Fact]
    public void Rename_NameOverTheLimit_Throws_AndExactlyTheLimitIsAccepted()
    {
        var category = GroceryCategory.Create(Guid.NewGuid(), "Dairy", 0);

        Assert.Throws<DomainException>(() => category.Rename(new string('a', GroceryCategory.MaxNameLength + 1)));
        Assert.Equal("Dairy", category.Name);
        category.Rename(new string('a', GroceryCategory.MaxNameLength));
        Assert.Equal(GroceryCategory.MaxNameLength, category.Name.Length);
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
