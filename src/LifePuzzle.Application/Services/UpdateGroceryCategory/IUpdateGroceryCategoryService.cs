using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.UpdateGroceryCategory;

public interface IUpdateGroceryCategoryService : IService<UpdateGroceryCategoryCommand, GroceryCategoryResponse>
{
}
