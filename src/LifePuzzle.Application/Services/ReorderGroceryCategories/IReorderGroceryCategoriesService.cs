using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.ReorderGroceryCategories;

public interface IReorderGroceryCategoriesService : IService<ReorderGroceryCategoriesCommand, IReadOnlyList<GroceryCategoryResponse>>
{
}
