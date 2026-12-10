using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.SetGroceryListStatus;

public interface ISetGroceryListStatusService : IService<SetGroceryListStatusCommand, GroceryListResponse>
{
}
