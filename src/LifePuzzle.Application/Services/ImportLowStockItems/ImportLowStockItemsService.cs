using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.Common;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.ImportLowStockItems;

/// <summary>
/// Puts every pantry item that is running low on the list, linked so that putting the list away restocks it.
/// Pantry items already linked from the list are skipped, so importing twice adds nothing new.
/// </summary>
public sealed class ImportLowStockItemsService(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
    IPantryItemRepository pantryRepository,
    IGroceryListNotifier notifier)
    : IImportLowStockItemsService
{
    public async Task<Result<LowStockImportResponse>> ExecuteAsync(GroceryListKey request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.HouseholdId, request.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<LowStockImportResponse>(GroceryListErrors.NotFound(request.GroceryListId));
        }

        if (list.IsDone)
        {
            return Result.Failure<LowStockImportResponse>(GroceryListErrors.Done());
        }

        var alreadyLinked = await itemRepository.GetLinkedPantryItemIdsAsync(list.Id, cancellationToken);
        var lowStock = await pantryRepository.GetLowStockAsync(list.HouseholdId, GroceryList.MaxItems + alreadyLinked.Count, cancellationToken);
        var missing = lowStock.Where(p => !alreadyLinked.Contains(p.Id)).ToList();
        if (missing.Count == 0)
        {
            return new LowStockImportResponse([]);
        }

        if (await itemRepository.CountAsync(list.Id, cancellationToken) + missing.Count > GroceryList.MaxItems)
        {
            return Result.Failure<LowStockImportResponse>(GroceryListErrors.Full());
        }

        // Imported items are uncategorised, so they go consecutively at the end of that group.
        var firstPosition = await itemRepository.GetNextPositionAsync(list.Id, categoryId: null, cancellationToken);
        var added = missing
            .Select((p, index) => GroceryItem.Create(
                list.Id,
                p.Name,
                quantity: null,
                category: null,
                pantryLink: new PantryLink(p.Id, PantryLinkResolver.DefaultQuantity),
                position: firstPosition + index))
            .ToList();
        added.ForEach(itemRepository.Add);
        await itemRepository.SaveChangesAsync(cancellationToken);

        var responses = added.Select(GroceryListMapping.ToResponse).ToList();
        foreach (var response in responses)
        {
            await notifier.GroceryItemCreatedAsync(list.HouseholdId, response);
        }

        return new LowStockImportResponse(responses);
    }
}
