namespace LifePuzzle.Contracts.GroceryLists;

public sealed class SetGroceryListShopperRequest
{
    /// <summary>The household member who is out shopping for the list. Null clears it (nobody is shopping).</summary>
    public Guid? MemberId { get; init; }
}
