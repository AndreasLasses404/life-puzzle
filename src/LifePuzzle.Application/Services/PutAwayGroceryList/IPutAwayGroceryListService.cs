using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.PutAwayGroceryList;

public interface IPutAwayGroceryListService : IService<GroceryListKey, PutAwayResponse>
{
}
