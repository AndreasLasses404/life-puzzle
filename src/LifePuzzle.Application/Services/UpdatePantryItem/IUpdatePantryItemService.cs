using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Services.UpdatePantryItem;

public interface IUpdatePantryItemService : IService<UpdatePantryItemCommand, PantryItemResponse>
{
}
