using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.Common;

/// <summary>Turns a request's pantry link fields into a <see cref="PantryLink"/>, checking the pantry item is the household's.</summary>
internal static class PantryLinkResolver
{
    public const decimal DefaultQuantity = 1m;

    public static async Task<Result<PantryLink?>> ResolvePantryLinkAsync(
        this IPantryItemRepository pantryRepository,
        Guid householdId,
        Guid? pantryItemId,
        decimal? pantryQuantity,
        CancellationToken cancellationToken)
    {
        if (pantryItemId is not { } id)
        {
            return pantryQuantity is null
                ? Result.Success<PantryLink?>(null)
                : Result.Failure<PantryLink?>(GroceryListErrors.PantryQuantityWithoutPantryItem());
        }

        if (!await pantryRepository.ExistsAsync(householdId, id, cancellationToken))
        {
            return Result.Failure<PantryLink?>(GroceryListErrors.PantryItemNotFound(id));
        }

        return new PantryLink(id, pantryQuantity ?? DefaultQuantity);
    }
}
