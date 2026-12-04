using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Queries.GetPantryItems;

public interface IGetPantryItemsQuery : IQuery<GetPantryItemsRequest, PagedResponse<PantryItemResponse>>
{
}
