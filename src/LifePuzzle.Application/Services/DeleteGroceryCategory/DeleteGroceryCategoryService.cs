using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.DeleteGroceryCategory;

/// <summary>Removes a category that no item uses, closing the gap it leaves in the order.</summary>
public sealed class DeleteGroceryCategoryService(
    IGroceryListRepository listRepository,
    IGroceryCategoryRepository categoryRepository,
    IGroceryListNotifier notifier)
    : IDeleteGroceryCategoryService
{
    public async Task<Result<Unit>> ExecuteAsync(GroceryCategoryKey request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.List.HouseholdId, request.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<Unit>(GroceryListErrors.NotFound(request.List.GroceryListId));
        }

        var category = await categoryRepository.GetAsync(list.Id, request.CategoryId, cancellationToken);
        if (category is null)
        {
            return Result.Failure<Unit>(GroceryListErrors.CategoryNotFound(request.CategoryId));
        }

        if (await categoryRepository.HasItemsAsync(category.Id, cancellationToken))
        {
            return Result.Failure<Unit>(GroceryListErrors.CategoryNotEmpty(category.Id));
        }

        // Keep positions dense (0..n-1) and in their relative order.
        var remaining = (await categoryRepository.GetByListAsync(list.Id, cancellationToken))
            .Where(c => c.Id != category.Id)
            .OrderBy(c => c.Position)
            .ToList();
        for (var position = 0; position < remaining.Count; position++)
        {
            remaining[position].MoveTo(position);
        }

        categoryRepository.Remove(category);
        try
        {
            await categoryRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            // An item was added to the category (a foreign key violation), or the category changed, since it was read.
            return Result.Failure<Unit>(GroceryListErrors.CategoryNotEmpty(category.Id));
        }

        await notifier.GroceryCategoryDeletedAsync(new GroceryCategoryDeletedEvent(list.HouseholdId, list.Id, category.Id));
        return Unit.Value;
    }
}
