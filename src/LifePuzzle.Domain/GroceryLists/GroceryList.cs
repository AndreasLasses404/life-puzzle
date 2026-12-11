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

    public GroceryListStatus Status { get; private set; }

    /// <summary>When the list was marked done; null unless <see cref="Status"/> is <see cref="GroceryListStatus.Done"/>.</summary>
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    /// <summary>The member who marked the list done; null unless it is done (or if that member has since been deleted).</summary>
    public Guid? CompletedByMemberId { get; private set; }

    public bool IsDone => Status == GroceryListStatus.Done;

    private GroceryList(Guid id, Guid householdId)
        : base(id)
    {
        HouseholdId = householdId;
        Status = GroceryListStatus.Active;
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

    /// <summary>
    /// Marks the list done, recording when and by whom, and clears the shopper. Does nothing if it is already done,
    /// so the original completion time and member are kept.
    /// </summary>
    public void MarkDone(Guid memberId, DateTimeOffset completedAtUtc)
    {
        if (IsDone)
        {
            return;
        }

        Status = GroceryListStatus.Done;
        CompletedAtUtc = new DateTimeOffset(
            completedAtUtc.Ticks - completedAtUtc.Ticks % TimeSpan.TicksPerMicrosecond,
            completedAtUtc.Offset);
        CompletedByMemberId = memberId;
        ShopperMemberId = null;
    }

    /// <summary>Makes a done list active again and clears who completed it and when. Does nothing if it is already active.</summary>
    public void Reopen()
    {
        if (!IsDone)
        {
            return;
        }

        Status = GroceryListStatus.Active;
        CompletedAtUtc = null;
        CompletedByMemberId = null;
    }
}
