using LifePuzzle.Api.Endpoints.HouseholdAccess;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetPantryItemById;
using LifePuzzle.Application.Queries.GetPantryItems;
using LifePuzzle.Application.Services.AdjustPantryItem;
using LifePuzzle.Application.Services.CreatePantryItem;
using LifePuzzle.Application.Services.DeletePantryItem;
using LifePuzzle.Application.Services.UpdatePantryItem;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Api.Endpoints.Pantry;

public sealed class PantryItemEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/households/{householdId:guid}/pantry-items")
            .WithTags("Pantry")
            .RequireHouseholdMember();

        group.MapGet("/", GetPantryItemsAsync)
            .WithName("GetPantryItems")
            .Produces<PagedResponse<PantryItemResponse>>(StatusCodes.Status200OK);

        group.MapGet("/{pantryItemId:guid}", GetPantryItemByIdAsync)
            .WithName("GetPantryItemById")
            .Produces<PantryItemResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreatePantryItemAsync)
            .WithName("CreatePantryItem")
            .Produces<PantryItemResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        group.MapPut("/{pantryItemId:guid}", UpdatePantryItemAsync)
            .WithName("UpdatePantryItem")
            .Produces<PantryItemResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        // An adjustment is applied, not stored, so it has no resource of its own: 200 with the updated item.
        group.MapPost("/{pantryItemId:guid}/adjustments", AdjustPantryItemAsync)
            .WithName("AdjustPantryItem")
            .Produces<PantryItemResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{pantryItemId:guid}", DeletePantryItemAsync)
            .WithName("DeletePantryItem")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> GetPantryItemsAsync(
        Guid householdId,
        IGetPantryItemsQuery query,
        CancellationToken cancellationToken,
        bool lowStock = false,
        bool expiringSoon = false,
        bool needsAttention = false,
        string? storagePlace = null,
        int page = 1,
        int pageSize = 20)
    {
        var result = await query.ExecuteAsync(
            new GetPantryItemsRequest(
                householdId,
                lowStock,
                expiringSoon,
                needsAttention,
                storagePlace,
                new PagedRequest(page, pageSize)),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> GetPantryItemByIdAsync(
        Guid householdId,
        Guid pantryItemId,
        IGetPantryItemByIdQuery query,
        CancellationToken cancellationToken)
    {
        var result = await query.ExecuteAsync(new PantryItemKey(householdId, pantryItemId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> CreatePantryItemAsync(
        Guid householdId,
        CreatePantryItemRequest request,
        ICreatePantryItemService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new CreatePantryItemCommand(householdId, request), cancellationToken);
        return result.IsSuccess
            ? Results.CreatedAtRoute("GetPantryItemById", new { householdId, pantryItemId = result.Value.Id }, result.Value)
            : result.ToProblem();
    }

    private static async Task<IResult> UpdatePantryItemAsync(
        Guid householdId,
        Guid pantryItemId,
        UpdatePantryItemRequest request,
        IUpdatePantryItemService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new UpdatePantryItemCommand(new PantryItemKey(householdId, pantryItemId), request),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> AdjustPantryItemAsync(
        Guid householdId,
        Guid pantryItemId,
        AdjustPantryItemRequest request,
        IAdjustPantryItemService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new AdjustPantryItemCommand(new PantryItemKey(householdId, pantryItemId), request),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> DeletePantryItemAsync(
        Guid householdId,
        Guid pantryItemId,
        IDeletePantryItemService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new PantryItemKey(householdId, pantryItemId), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.ToProblem();
    }
}
