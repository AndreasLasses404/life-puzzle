using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.CreateGroceryCategory;

/// <summary>Adds a category at the end of the list's order.</summary>
public sealed class CreateGroceryCategoryService(
    IGroceryListRepository listRepository,
    IGroceryCategoryRepository categoryRepository,
    IGroceryListNotifier notifier)
    : ICreateGroceryCategoryService
{
    public async Task<Result<GroceryCategoryResponse>> ExecuteAsync(CreateGroceryCategoryCommand request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.List.HouseholdId, request.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryCategoryResponse>(GroceryListErrors.NotFound(request.List.GroceryListId));
        }

        var name = request.Body.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > GroceryCategory.MaxNameLength)
        {
            return Result.Failure<GroceryCategoryResponse>(GroceryListErrors.InvalidCategoryName());
        }

        var categories = await categoryRepository.GetByListAsync(list.Id, cancellationToken);
        var normalized = GroceryCategory.Normalize(name);
        if (categories.Any(c => c.NormalizedName == normalized))
        {
            return Result.Failure<GroceryCategoryResponse>(GroceryListErrors.CategoryAlreadyExists(name));
        }

        // A soft limit: two simultaneous adds to a full list can overshoot it by one, which is harmless.
        if (categories.Count >= GroceryCategory.MaxPerList)
        {
            return Result.Failure<GroceryCategoryResponse>(GroceryListErrors.CategoriesFull());
        }

        var category = GroceryCategory.Create(list.Id, name, categories.Count);
        categoryRepository.Add(category);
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
        await notifier.GroceryCategoryCreatedAsync(list.HouseholdId, response);
        return response;
    }
}
