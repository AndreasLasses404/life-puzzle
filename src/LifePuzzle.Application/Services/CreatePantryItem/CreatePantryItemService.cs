using LifePuzzle.Application.Common;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Pantry;
using LifePuzzle.Domain.Pantry;

namespace LifePuzzle.Application.Services.CreatePantryItem;

public sealed class CreatePantryItemService(
    IPantryItemRepository itemRepository,
    IPantryNotifier notifier,
    TimeProvider timeProvider)
    : ICreatePantryItemService
{
    public async Task<Result<PantryItemResponse>> ExecuteAsync(CreatePantryItemCommand request, CancellationToken cancellationToken)
    {
        var body = request.Body;
        var item = PantryItem.Create(
            request.HouseholdId,
            body.Name,
            body.Quantity,
            body.Unit,
            PantryMapping.ParseStoragePlace(body.StoragePlace),
            body.FrozenOn,
            body.BestBefore,
            body.LowStockThreshold);
        itemRepository.Add(item);
        await itemRepository.SaveChangesAsync(cancellationToken);

        var response = item.ToResponse(timeProvider.Today());
        await notifier.PantryItemCreatedAsync(response);
        return response;
    }
}
