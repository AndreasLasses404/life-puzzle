using LifePuzzle.Api.Endpoints.HouseholdAccess;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetGroceryCategoryById;
using LifePuzzle.Application.Services.CreateGroceryCategory;
using LifePuzzle.Application.Services.DeleteGroceryCategory;
using LifePuzzle.Application.Services.ReorderGroceryCategories;
using LifePuzzle.Application.Services.UpdateGroceryCategory;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Api.Endpoints.GroceryLists;

public sealed class GroceryCategoryEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/households/{householdId:guid}/grocery-lists/{groceryListId:guid}/categories")
            .WithTags("Grocery lists")
            .RequireHouseholdMember();

        group.MapGet("/{categoryId:guid}", GetGroceryCategoryByIdAsync)
            .WithName("GetGroceryCategoryById")
            .Produces<GroceryCategoryResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateGroceryCategoryAsync)
            .WithName("CreateGroceryCategory")
            .WithSummary("Add a category at the end of the list's order; its name is unique within the list ignoring case.")
            .Produces<GroceryCategoryResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        // The order is applied to every category at once, so it is a resource of its own rather than a per-category update.
        group.MapPut("/order", ReorderGroceryCategoriesAsync)
            .WithName("ReorderGroceryCategories")
            .WithSummary("Store a new order for the list's categories; the ids must be exactly the list's current categories.")
            .Produces<IReadOnlyList<GroceryCategoryResponse>>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{categoryId:guid}", UpdateGroceryCategoryAsync)
            .WithName("UpdateGroceryCategory")
            .WithSummary("Rename a category; the new name is unique within the list ignoring case. Its position is unchanged.")
            .Produces<GroceryCategoryResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{categoryId:guid}", DeleteGroceryCategoryAsync)
            .WithName("DeleteGroceryCategory")
            .WithSummary("Remove a category that no item uses.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> GetGroceryCategoryByIdAsync(
        Guid householdId,
        Guid groceryListId,
        Guid categoryId,
        IGetGroceryCategoryByIdQuery query,
        CancellationToken cancellationToken)
    {
        var result = await query.ExecuteAsync(CategoryKey(householdId, groceryListId, categoryId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> CreateGroceryCategoryAsync(
        Guid householdId,
        Guid groceryListId,
        CreateGroceryCategoryRequest request,
        ICreateGroceryCategoryService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new CreateGroceryCategoryCommand(new GroceryListKey(householdId, groceryListId), request),
            cancellationToken);
        return result.IsSuccess
            ? Results.CreatedAtRoute(
                "GetGroceryCategoryById",
                new { householdId, groceryListId, categoryId = result.Value.Id },
                result.Value)
            : result.ToProblem();
    }

    private static async Task<IResult> UpdateGroceryCategoryAsync(
        Guid householdId,
        Guid groceryListId,
        Guid categoryId,
        UpdateGroceryCategoryRequest request,
        IUpdateGroceryCategoryService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new UpdateGroceryCategoryCommand(CategoryKey(householdId, groceryListId, categoryId), request),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> ReorderGroceryCategoriesAsync(
        Guid householdId,
        Guid groceryListId,
        ReorderGroceryCategoriesRequest request,
        IReorderGroceryCategoriesService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new ReorderGroceryCategoriesCommand(new GroceryListKey(householdId, groceryListId), request),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> DeleteGroceryCategoryAsync(
        Guid householdId,
        Guid groceryListId,
        Guid categoryId,
        IDeleteGroceryCategoryService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(CategoryKey(householdId, groceryListId, categoryId), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.ToProblem();
    }

    private static GroceryCategoryKey CategoryKey(Guid householdId, Guid groceryListId, Guid categoryId) =>
        new(new GroceryListKey(householdId, groceryListId), categoryId);
}
