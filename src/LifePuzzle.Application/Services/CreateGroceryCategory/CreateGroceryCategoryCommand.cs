using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.CreateGroceryCategory;

public sealed record CreateGroceryCategoryCommand(GroceryListKey List, CreateGroceryCategoryRequest Body);
