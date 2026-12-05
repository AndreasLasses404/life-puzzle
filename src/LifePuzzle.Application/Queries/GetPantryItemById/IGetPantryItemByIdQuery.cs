using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Queries.GetPantryItemById;

public interface IGetPantryItemByIdQuery : IQuery<PantryItemKey, PantryItemResponse>
{
}
