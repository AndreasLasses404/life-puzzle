using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.ImportLowStockItems;

public interface IImportLowStockItemsService : IService<GroceryListKey, LowStockImportResponse>
{
}
