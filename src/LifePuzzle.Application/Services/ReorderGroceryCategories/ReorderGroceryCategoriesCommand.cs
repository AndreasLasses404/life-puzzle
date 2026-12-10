using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.ReorderGroceryCategories;

public sealed record ReorderGroceryCategoriesCommand(GroceryListKey List, ReorderGroceryCategoriesRequest Body);
