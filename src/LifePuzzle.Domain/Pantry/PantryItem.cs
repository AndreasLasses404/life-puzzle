using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Exceptions;

namespace LifePuzzle.Domain.Pantry;

/// <summary>Something the household has at home, and how much of it is left.</summary>
public sealed class PantryItem : AuditableEntity
{
    public const int MaxNameLength = 100;
    public const int MaxUnitLength = 20;
    /// <summary>An item is expiring soon when its best-before date is at most this many days away (or past).</summary>
    public const int ExpiringSoonDays = 3;

    /// <summary>Quantities are stored as numeric(12,3).</summary>
    public const int QuantityDecimals = 3;
    public const decimal MaxQuantity = 999_999_999.999m;

    public Guid HouseholdId { get; private set; }

    public string Name { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>Free text such as "pcs", "kg" or "cans"; null when the quantity is a plain count.</summary>
    public string? Unit { get; private set; }

    /// <summary>Where the item is kept; null when not given.</summary>
    public StoragePlace? StoragePlace { get; private set; }

    /// <summary>When the item went into the freezer; only allowed when <see cref="StoragePlace"/> is Freezer.</summary>
    public DateOnly? FrozenOn { get; private set; }

    public DateOnly? BestBefore { get; private set; }

    /// <summary>At or below this quantity the item is running low; null means never.</summary>
    public decimal? LowStockThreshold { get; private set; }

    public bool IsLowStock => LowStockThreshold is { } threshold && Quantity <= threshold;

    /// <summary>Best-before minus <paramref name="today"/> in days (negative when past); null without a best-before date.</summary>
    public int? DaysUntilExpiry(DateOnly today) =>
        BestBefore is { } bestBefore ? bestBefore.DayNumber - today.DayNumber : null;

    /// <summary>True when a best-before date is set and it is at most <see cref="ExpiringSoonDays"/> days away, or past.</summary>
    public bool IsExpiringSoon(DateOnly today) => DaysUntilExpiry(today) is <= ExpiringSoonDays;

    private PantryItem(Guid id, Guid householdId)
        : base(id)
    {
        HouseholdId = householdId;
        Name = string.Empty;
    }

    // EF Core materialization.
    private PantryItem()
    {
        Name = string.Empty;
    }

    public static PantryItem Create(
        Guid householdId,
        string name,
        decimal quantity,
        string? unit,
        StoragePlace? storagePlace,
        DateOnly? frozenOn,
        DateOnly? bestBefore,
        decimal? lowStockThreshold)
    {
        var item = new PantryItem(Guid.NewGuid(), householdId);
        item.Update(name, quantity, unit, storagePlace, frozenOn, bestBefore, lowStockThreshold);
        return item;
    }

    public void Update(
        string name,
        decimal quantity,
        string? unit,
        StoragePlace? storagePlace,
        DateOnly? frozenOn,
        DateOnly? bestBefore,
        decimal? lowStockThreshold)
    {
        if (frozenOn is not null && storagePlace != Pantry.StoragePlace.Freezer)
        {
            throw new DomainException("Frozen-on can only be set for items stored in the Freezer.");
        }

        Name = Guard.RequiredText(name, MaxNameLength, "Name");
        Quantity = ValidQuantity(quantity, "Quantity");
        Unit = OptionalText(unit, MaxUnitLength, "Unit");
        StoragePlace = storagePlace;
        FrozenOn = frozenOn;
        BestBefore = bestBefore;
        LowStockThreshold = lowStockThreshold is { } threshold ? ValidQuantity(threshold, "Low stock threshold") : null;
    }

    /// <summary>Adds (or, when negative, takes away) <paramref name="delta"/>; the quantity never drops below zero.</summary>
    public void Adjust(decimal delta)
    {
        if (delta == 0)
        {
            throw new DomainException("An adjustment cannot be zero.");
        }

        Quantity = ValidQuantity(Math.Max(0, Quantity + delta), "Quantity");
    }

    private static decimal ValidQuantity(decimal value, string fieldName)
    {
        if (value < 0 || value > MaxQuantity || decimal.Round(value, QuantityDecimals) != value)
        {
            throw new DomainException(
                $"{fieldName} must be between 0 and {MaxQuantity} with at most {QuantityDecimals} decimals.");
        }

        return value;
    }

    private static string? OptionalText(string? value, int maxLength, string fieldName) =>
        string.IsNullOrWhiteSpace(value) ? null : Guard.RequiredText(value, maxLength, fieldName);
}
