using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.GroceryLists;

public sealed class SetGroceryListStatusRequest
{
    /// <summary>"Done" locks the list's items and records who completed it and when; "Active" reopens it.</summary>
    [Required]
    [AllowedValues("Active", "Done")]
    public string Status { get; init; } = string.Empty;
}
