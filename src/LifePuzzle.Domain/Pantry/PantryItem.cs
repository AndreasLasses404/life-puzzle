using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Exceptions;

namespace LifePuzzle.Domain.Pantry;

/// <summary>Something the household has at home, and how much of it is left.</summary>
public sealed class PantryItem : AuditableEntity
{
    public const int MaxNameLength = 100;
    public const int MaxUnitLength = 20;
    public const int MaxLocationLength = 50;

    /// <summary>Quantities are stored as numeric(12,3).</summary>
    public const int QuantityDecimals = 3;
    public const decimal MaxQuantity = 999_999_999.999m;

    public Guid HouseholdId { get; private set; }

    public string Name { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>Free text such as "pcs", "kg" or "cans"; null when the quantity is a plain count.</summary>
    public string? Unit { get; private set; }

    /// <summary>Free text such as "Fridge" or "Freezer"; null when not given.</summary>
    public string? Location { get; private set; }

    public DateOnly? BestBefore { get; private set; }

    /// <summary>At or below this quantity the item is running low; null means never.</summary>
    public decimal? LowStockThreshold { get; private set; }

    public bool IsLowStock => LowStockThreshold is { } threshold && Quantity <= threshold;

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
        string? location,
        DateOnly? bestBefore,
        decimal? lowStockThreshold)
    {
        var item = new PantryItem(Guid.NewGuid(), householdId);
        item.Update(name, quantity, unit, location, bestBefore, lowStockThreshold);
        return item;
    }

    public void Update(
        string name,
        decimal quantity,
        string? unit,
        string? location,
        DateOnly? bestBefore,
        decimal? lowStockThreshold)
    {
        Name = Guard.RequiredText(name, MaxNameLength, "Name");
        Quantity = ValidQuantity(quantity, "Quantity");
        Unit = OptionalText(unit, MaxUnitLength, "Unit");
        Location = OptionalText(location, MaxLocationLength, "Location");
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
