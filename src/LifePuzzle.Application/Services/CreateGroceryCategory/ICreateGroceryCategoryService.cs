using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.CreateGroceryCategory;

public interface ICreateGroceryCategoryService : IService<CreateGroceryCategoryCommand, GroceryCategoryResponse>
{
}
