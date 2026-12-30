using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.UpdateGroceryCategory;

/// <summary>Renames a category; its position is unchanged. Allowed on a list of any status.</summary>
public sealed class UpdateGroceryCategoryService(
    IGroceryListRepository listRepository,
    IGroceryCategoryRepository categoryRepository,
    IGroceryListNotifier notifier)
    : IUpdateGroceryCategoryService
{
    public async Task<Result<GroceryCategoryResponse>> ExecuteAsync(UpdateGroceryCategoryCommand request, CancellationToken cancellationToken)
    {
        var key = request.Category;
        var list = await listRepository.GetAsync(key.List.HouseholdId, key.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryCategoryResponse>(GroceryListErrors.NotFound(key.List.GroceryListId));
        }

        var category = await categoryRepository.GetAsync(list.Id, key.CategoryId, cancellationToken);
        if (category is null)
        {
            return Result.Failure<GroceryCategoryResponse>(GroceryListErrors.CategoryNotFound(key.CategoryId));
        }

        var name = request.Body.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > GroceryCategory.MaxNameLength)
        {
            return Result.Failure<GroceryCategoryResponse>(GroceryListErrors.InvalidCategoryName());
        }

        // Nothing to change: no save and no notification.
        if (name == category.Name)
        {
            return category.ToResponse();
        }

        var categories = await categoryRepository.GetByListAsync(list.Id, cancellationToken);
        var normalized = GroceryCategory.Normalize(name);
        if (categories.Any(c => c.Id != category.Id && c.NormalizedName == normalized))
        {
            return Result.Failure<GroceryCategoryResponse>(GroceryListErrors.CategoryAlreadyExists(name));
        }

        category.Rename(name);
        try
        {
            await categoryRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            // Lost a race on the (list, normalized name) unique index.
            return Result.Failure<GroceryCategoryResponse>(GroceryListErrors.CategoryAlreadyExists(name));
        }

        var response = category.ToResponse();
        await notifier.GroceryCategoryUpdatedAsync(list.HouseholdId, response);
        return response;
    }
}
