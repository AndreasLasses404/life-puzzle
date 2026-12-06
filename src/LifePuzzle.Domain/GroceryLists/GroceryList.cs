using LifePuzzle.Domain.Common;

namespace LifePuzzle.Domain.GroceryLists;

/// <summary>
/// A named shopping list shared by everyone in a household. Its items are separate entities
/// (<see cref="GroceryItem"/>) so members can change them independently.
/// </summary>
public sealed class GroceryList : AuditableEntity
{
    public const int MaxNameLength = 100;

    /// <summary>Upper bound on items in one list, so a list (and its detail response) stays bounded.</summary>
    public const int MaxItems = 500;

    public Guid HouseholdId { get; private set; }

    public string Name { get; private set; }

    /// <summary>The household member currently out shopping for this list; null when nobody is.</summary>
    public Guid? ShopperMemberId { get; private set; }

    private GroceryList(Guid id, Guid householdId)
        : base(id)
    {
        HouseholdId = householdId;
        Name = string.Empty;
    }

    // EF Core materialization.
    private GroceryList()
    {
        Name = string.Empty;
    }

    public static GroceryList Create(Guid householdId, string name)
    {
        var list = new GroceryList(Guid.NewGuid(), householdId);
        list.Rename(name);
        return list;
    }

    public void Rename(string name)
    {
        Name = Guard.RequiredText(name, MaxNameLength, "Name");
    }

    /// <summary>Records who is out shopping for this list, or clears it with null.</summary>
    public void SetShopper(Guid? memberId)
    {
        ShopperMemberId = memberId;
    }
}
