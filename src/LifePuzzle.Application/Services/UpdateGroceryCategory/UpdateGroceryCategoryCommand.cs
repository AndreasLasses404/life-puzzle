using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.UpdateGroceryCategory;

public sealed record UpdateGroceryCategoryCommand(GroceryCategoryKey Category, UpdateGroceryCategoryRequest Body);
