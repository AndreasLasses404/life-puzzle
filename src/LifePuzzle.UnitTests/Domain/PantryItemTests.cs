using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.Pantry;

namespace LifePuzzle.UnitTests.Domain;

public class PantryItemTests
{
    [Fact]
    public void Create_TrimsTextAndStoresBlankOptionalsAsNull()
    {
        var item = PantryItem.Create(Guid.NewGuid(), " Rice ", 2m, " kg ", "  ", null, null);

        Assert.Equal("Rice", item.Name);
        Assert.Equal("kg", item.Unit);
        Assert.Null(item.Location);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0.0001)]
    public void Create_WithInvalidQuantity_Throws(decimal quantity)
    {
        Assert.Throws<DomainException>(() => PantryItem.Create(Guid.NewGuid(), "Rice", quantity, null, null, null, null));
    }

    [Fact]
    public void Create_WithNegativeThreshold_Throws()
    {
        Assert.Throws<DomainException>(() => PantryItem.Create(Guid.NewGuid(), "Rice", 1m, null, null, null, -1m));
    }

    [Theory]
    [InlineData(2, null, false)]
    [InlineData(2, "1", false)]
    [InlineData(1, "1", true)]
    [InlineData(0, "1", true)]
    public void IsLowStock_ComparesQuantityToThreshold(int quantity, string? threshold, bool expected)
    {
        var item = PantryItem.Create(Guid.NewGuid(), "Milk", quantity, null, null, null, threshold is null ? null : decimal.Parse(threshold));

        Assert.Equal(expected, item.IsLowStock);
    }

    [Fact]
    public void Adjust_AddsAndSubtracts()
    {
        var item = PantryItem.Create(Guid.NewGuid(), "Eggs", 6m, "pcs", null, null, null);

        item.Adjust(6m);
        item.Adjust(-2.5m);

        Assert.Equal(9.5m, item.Quantity);
    }

    [Fact]
    public void Adjust_BelowZero_StopsAtZero()
    {
        var item = PantryItem.Create(Guid.NewGuid(), "Eggs", 2m, "pcs", null, null, null);

        item.Adjust(-5m);

        Assert.Equal(0m, item.Quantity);
    }

    [Fact]
    public void Adjust_ByZero_Throws()
    {
        var item = PantryItem.Create(Guid.NewGuid(), "Eggs", 2m, "pcs", null, null, null);

        Assert.Throws<DomainException>(() => item.Adjust(0m));
    }
}
