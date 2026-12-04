using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Services.CreatePantryItem;

public interface ICreatePantryItemService : IService<CreatePantryItemCommand, PantryItemResponse>
{
}
