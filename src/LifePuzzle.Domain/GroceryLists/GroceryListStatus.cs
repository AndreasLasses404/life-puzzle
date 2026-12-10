namespace LifePuzzle.Domain.GroceryLists;

public enum GroceryListStatus
{
    /// <summary>The list is being used; its items can change.</summary>
    Active = 1,

    /// <summary>The shopping is finished; the list's items are locked until it is reopened.</summary>
    Done = 2,
}
