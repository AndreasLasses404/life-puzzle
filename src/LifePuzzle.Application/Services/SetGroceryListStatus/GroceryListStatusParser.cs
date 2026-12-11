using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.SetGroceryListStatus;

/// <summary>Parses the exact names "Active" and "Done"; not numbers and not other casings.</summary>
public static class GroceryListStatusParser
{
    public static bool TryParse(string? value, out GroceryListStatus status)
    {
        switch (value)
        {
            case nameof(GroceryListStatus.Active):
                status = GroceryListStatus.Active;
                return true;
            case nameof(GroceryListStatus.Done):
                status = GroceryListStatus.Done;
                return true;
            default:
                status = default;
                return false;
        }
    }
}
