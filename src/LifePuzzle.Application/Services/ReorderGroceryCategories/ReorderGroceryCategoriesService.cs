using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.ReorderGroceryCategories;

/// <summary>Stores a new order for all of a list's categories; the ids must be exactly the current categories.</summary>
public sealed class ReorderGroceryCategoriesService(
    IGroceryListRepository listRepository,
    IGroceryCategoryRepository categoryRepository,
    IGroceryListNotifier notifier)
    : IReorderGroceryCategoriesService
{
    public async Task<Result<IReadOnlyList<GroceryCategoryResponse>>> ExecuteAsync(
        ReorderGroceryCategoriesCommand request,
        CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.List.HouseholdId, request.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<IReadOnlyList<GroceryCategoryResponse>>(GroceryListErrors.NotFound(request.List.GroceryListId));
        }

        var categories = await categoryRepository.GetByListAsync(list.Id, cancellationToken);
        var wanted = request.Body.CategoryIds;
        var byId = categories.ToDictionary(c => c.Id);
        if (wanted.Count != categories.Count || wanted.Distinct().Count() != wanted.Count || wanted.Any(id => !byId.ContainsKey(id)))
        {
            return Result.Failure<IReadOnlyList<GroceryCategoryResponse>>(GroceryListErrors.CategoryOrderMismatch());
        }

        for (var position = 0; position < wanted.Count; position++)
        {
            byId[wanted[position]].MoveTo(position);
        }

        try
        {
            await categoryRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            return Result.Failure<IReadOnlyList<GroceryCategoryResponse>>(GroceryListErrors.CategoryConflict());
        }

        IReadOnlyList<GroceryCategoryResponse> ordered = wanted.Select(id => byId[id].ToResponse()).ToList();
        await notifier.GroceryCategoriesReorderedAsync(new GroceryCategoriesReorderedEvent(list.HouseholdId, list.Id, ordered));
        return Result.Success(ordered);
    }
}
