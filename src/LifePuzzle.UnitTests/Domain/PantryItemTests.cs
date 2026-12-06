using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.Pantry;

namespace LifePuzzle.UnitTests.Domain;

public class PantryItemTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);

    [Fact]
    public void Create_TrimsTextAndStoresBlankOptionalsAsNull()
    {
        var item = PantryItem.Create(Guid.NewGuid(), " Rice ", 2m, " kg ", null, null, null, null);

        Assert.Equal("Rice", item.Name);
        Assert.Equal("kg", item.Unit);
        Assert.Null(item.StoragePlace);
        Assert.Null(item.FrozenOn);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0.0001)]
    public void Create_WithInvalidQuantity_Throws(decimal quantity)
    {
        Assert.Throws<DomainException>(() => PantryItem.Create(Guid.NewGuid(), "Rice", quantity, null, null, null, null, null));
    }

    [Fact]
    public void Create_WithNegativeThreshold_Throws()
    {
        Assert.Throws<DomainException>(() => PantryItem.Create(Guid.NewGuid(), "Rice", 1m, null, null, null, null, -1m));
    }

    [Theory]
    [InlineData(2, null, false)]
    [InlineData(2, "1", false)]
    [InlineData(1, "1", true)]
    [InlineData(0, "1", true)]
    public void IsLowStock_ComparesQuantityToThreshold(int quantity, string? threshold, bool expected)
    {
        var item = PantryItem.Create(Guid.NewGuid(), "Milk", quantity, null, null, null, null, threshold is null ? null : decimal.Parse(threshold));

        Assert.Equal(expected, item.IsLowStock);
    }

    [Fact]
    public void Adjust_AddsAndSubtracts()
    {
        var item = PantryItem.Create(Guid.NewGuid(), "Eggs", 6m, "pcs", null, null, null, null);

        item.Adjust(6m);
        item.Adjust(-2.5m);

        Assert.Equal(9.5m, item.Quantity);
    }

    [Fact]
    public void Adjust_BelowZero_StopsAtZero()
    {
        var item = PantryItem.Create(Guid.NewGuid(), "Eggs", 2m, "pcs", null, null, null, null);

        item.Adjust(-5m);

        Assert.Equal(0m, item.Quantity);
    }

    [Fact]
    public void Adjust_ByZero_Throws()
    {
        var item = PantryItem.Create(Guid.NewGuid(), "Eggs", 2m, "pcs", null, null, null, null);

        Assert.Throws<DomainException>(() => item.Adjust(0m));
    }

    [Fact]
    public void ExpiringSoonDays_IsThree()
    {
        Assert.Equal(3, PantryItem.ExpiringSoonDays);
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(-1, -1, true)]
    [InlineData(0, 0, true)]
    [InlineData(1, 1, true)]
    [InlineData(3, 3, true)]
    [InlineData(4, 4, false)]
    public void Expiry_IsRelativeToToday(int? offsetDays, int? expectedDays, bool expectedExpiringSoon)
    {
        var bestBefore = offsetDays is { } offset ? Today.AddDays(offset) : (DateOnly?)null;
        var item = PantryItem.Create(Guid.NewGuid(), "Milk", 1m, null, null, null, bestBefore, null);

        Assert.Equal(expectedDays, item.DaysUntilExpiry(Today));
        Assert.Equal(expectedExpiringSoon, item.IsExpiringSoon(Today));
    }

    [Theory]
    [InlineData(StoragePlace.Freezer)]
    [InlineData(null)]
    public void Create_WithoutFrozenOn_AnyPlaceIsAccepted(StoragePlace? place)
    {
        var item = PantryItem.Create(Guid.NewGuid(), "Peas", 1m, null, place, null, null, null);

        Assert.Equal(place, item.StoragePlace);
        Assert.Null(item.FrozenOn);
    }

    [Fact]
    public void Create_WithFrozenOnInTheFreezer_StoresIt()
    {
        var frozenOn = new DateOnly(2027, 1, 15);

        var item = PantryItem.Create(Guid.NewGuid(), "Peas", 1m, null, StoragePlace.Freezer, frozenOn, null, null);

        Assert.Equal(frozenOn, item.FrozenOn);
    }

    [Theory]
    [InlineData(StoragePlace.Fridge)]
    [InlineData(StoragePlace.Cupboard)]
    [InlineData(null)]
    public void Create_WithFrozenOnOutsideTheFreezer_Throws(StoragePlace? place)
    {
        Assert.Throws<DomainException>(
            () => PantryItem.Create(Guid.NewGuid(), "Peas", 1m, null, place, new DateOnly(2026, 12, 1), null, null));
    }

    [Fact]
    public void Update_MovingOutOfTheFreezerWhileKeepingFrozenOn_Throws()
    {
        var item = PantryItem.Create(Guid.NewGuid(), "Peas", 1m, null, StoragePlace.Freezer, new DateOnly(2026, 12, 1), null, null);

        Assert.Throws<DomainException>(
            () => item.Update("Peas", 1m, null, StoragePlace.Fridge, new DateOnly(2026, 12, 1), null, null));
    }

    [Fact]
    public void Update_MovingOutOfTheFreezerClearingFrozenOn_Succeeds()
    {
        var item = PantryItem.Create(Guid.NewGuid(), "Peas", 1m, null, StoragePlace.Freezer, new DateOnly(2026, 12, 1), null, null);

        item.Update("Peas", 1m, null, StoragePlace.Fridge, null, null, null);

        Assert.Equal(StoragePlace.Fridge, item.StoragePlace);
        Assert.Null(item.FrozenOn);
    }
}
