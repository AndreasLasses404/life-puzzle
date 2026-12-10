using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Queries.GetGroceryCategoryById;

public interface IGetGroceryCategoryByIdQuery : IQuery<GroceryCategoryKey, GroceryCategoryResponse>
{
}
