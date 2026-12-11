using LifePuzzle.Api.Endpoints.HouseholdAccess;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetGroceryItemById;
using LifePuzzle.Application.Queries.GetGroceryItems;
using LifePuzzle.Application.Services.CreateGroceryItem;
using LifePuzzle.Application.Services.DeleteGroceryItem;
using LifePuzzle.Application.Services.MoveGroceryItem;
using LifePuzzle.Application.Services.UpdateGroceryItem;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Api.Endpoints.GroceryLists;

public sealed class GroceryItemEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/households/{householdId:guid}/grocery-lists/{groceryListId:guid}/items")
            .WithTags("Grocery lists")
            .RequireHouseholdMember();

        group.MapGet("/", GetGroceryItemsAsync)
            .WithName("GetGroceryItems")
            .Produces<PagedResponse<GroceryItemResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{groceryItemId:guid}", GetGroceryItemByIdAsync)
            .WithName("GetGroceryItemById")
            .Produces<GroceryItemResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateGroceryItemAsync)
            .WithName("CreateGroceryItem")
            .Produces<GroceryItemResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{groceryItemId:guid}", UpdateGroceryItemAsync)
            .WithName("UpdateGroceryItem")
            .Produces<GroceryItemResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{groceryItemId:guid}/position", MoveGroceryItemAsync)
            .WithName("MoveGroceryItem")
            .WithSummary("Moves an item to a category and position")
            .Produces<GroceryItemsReorderedEvent>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{groceryItemId:guid}", DeleteGroceryItemAsync)
            .WithName("DeleteGroceryItem")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> GetGroceryItemsAsync(
        Guid householdId,
        Guid groceryListId,
        IGetGroceryItemsQuery query,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20)
    {
        var result = await query.ExecuteAsync(
            new GetGroceryItemsRequest(new GroceryListKey(householdId, groceryListId), new PagedRequest(page, pageSize)),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> GetGroceryItemByIdAsync(
        Guid householdId,
        Guid groceryListId,
        Guid groceryItemId,
        IGetGroceryItemByIdQuery query,
        CancellationToken cancellationToken)
    {
        var result = await query.ExecuteAsync(ItemKey(householdId, groceryListId, groceryItemId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> CreateGroceryItemAsync(
        Guid householdId,
        Guid groceryListId,
        CreateGroceryItemRequest request,
        ICreateGroceryItemService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new CreateGroceryItemCommand(new GroceryListKey(householdId, groceryListId), request),
            cancellationToken);
        return result.IsSuccess
            ? Results.CreatedAtRoute(
                "GetGroceryItemById",
                new { householdId, groceryListId, groceryItemId = result.Value.Id },
                result.Value)
            : result.ToProblem();
    }

    private static async Task<IResult> UpdateGroceryItemAsync(
        Guid householdId,
        Guid groceryListId,
        Guid groceryItemId,
        UpdateGroceryItemRequest request,
        IUpdateGroceryItemService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new UpdateGroceryItemCommand(ItemKey(householdId, groceryListId, groceryItemId), request),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> MoveGroceryItemAsync(
        Guid householdId,
        Guid groceryListId,
        Guid groceryItemId,
        MoveGroceryItemRequest request,
        IMoveGroceryItemService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new MoveGroceryItemCommand(ItemKey(householdId, groceryListId, groceryItemId), request),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> DeleteGroceryItemAsync(
        Guid householdId,
        Guid groceryListId,
        Guid groceryItemId,
        IDeleteGroceryItemService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(ItemKey(householdId, groceryListId, groceryItemId), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.ToProblem();
    }

    private static GroceryItemKey ItemKey(Guid householdId, Guid groceryListId, Guid groceryItemId) =>
        new(new GroceryListKey(householdId, groceryListId), groceryItemId);
}
