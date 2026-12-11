using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Queries.GetGroceryCategoryById;

public sealed class GetGroceryCategoryByIdQuery(IGroceryListRepository listRepository, IGroceryCategoryRepository categoryRepository)
    : IGetGroceryCategoryByIdQuery
{
    public async Task<Result<GroceryCategoryResponse>> ExecuteAsync(GroceryCategoryKey request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.List.HouseholdId, request.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryCategoryResponse>(GroceryListErrors.NotFound(request.List.GroceryListId));
        }

        var category = await categoryRepository.GetAsync(list.Id, request.CategoryId, cancellationToken);
        if (category is null)
        {
            return Result.Failure<GroceryCategoryResponse>(GroceryListErrors.CategoryNotFound(request.CategoryId));
        }

        return category.ToResponse();
    }
}
