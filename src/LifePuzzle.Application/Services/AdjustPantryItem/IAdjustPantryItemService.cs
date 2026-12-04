using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Services.AdjustPantryItem;

public interface IAdjustPantryItemService : IService<AdjustPantryItemCommand, PantryItemResponse>
{
}
