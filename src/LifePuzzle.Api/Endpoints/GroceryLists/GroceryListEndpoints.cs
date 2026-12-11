using LifePuzzle.Api.Endpoints.HouseholdAccess;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetGroceryListById;
using LifePuzzle.Application.Queries.GetGroceryLists;
using LifePuzzle.Application.Services.CreateGroceryList;
using LifePuzzle.Application.Services.DeleteGroceryList;
using LifePuzzle.Application.Services.ImportLowStockItems;
using LifePuzzle.Application.Services.PutAwayGroceryList;
using LifePuzzle.Application.Services.SetGroceryListShopper;
using LifePuzzle.Application.Services.SetGroceryListStatus;
using LifePuzzle.Application.Services.UpdateGroceryList;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Api.Endpoints.GroceryLists;

public sealed class GroceryListEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/households/{householdId:guid}/grocery-lists")
            .WithTags("Grocery lists")
            .RequireHouseholdMember();

        group.MapGet("/", GetGroceryListsAsync)
            .WithName("GetGroceryLists")
            .WithSummary("List the household's grocery lists, newest first; the optional status (Active or Done) filters them.")
            .Produces<PagedResponse<GroceryListResponse>>(StatusCodes.Status200OK)
            .ProducesValidationProblem();

        group.MapGet("/{groceryListId:guid}", GetGroceryListByIdAsync)
            .WithName("GetGroceryListById")
            .Produces<GroceryListDetailResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateGroceryListAsync)
            .WithName("CreateGroceryList")
            .Produces<GroceryListResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        group.MapPut("/{groceryListId:guid}", UpdateGroceryListAsync)
            .WithName("UpdateGroceryList")
            .Produces<GroceryListResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        // Any household member may record who is shopping, so this is its own small endpoint rather than part of the rename.
        group.MapPut("/{groceryListId:guid}/shopper", SetGroceryListShopperAsync)
            .WithName("SetGroceryListShopper")
            .WithSummary("Record which household member is out shopping for the list; a null memberId clears it.")
            .Produces<GroceryListResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{groceryListId:guid}/status", SetGroceryListStatusAsync)
            .WithName("SetGroceryListStatus")
            .WithSummary("Mark the list Done (recording who completed it and when, and clearing the shopper) or reopen it as Active.")
            .Produces<GroceryListResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{groceryListId:guid}", DeleteGroceryListAsync)
            .WithName("DeleteGroceryList")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // Imports and put-aways are applied, not stored, so they have no resource of their own: 200 with the outcome.
        group.MapPost("/{groceryListId:guid}/low-stock-imports", ImportLowStockItemsAsync)
            .WithName("ImportLowStockItems")
            .WithSummary("Add every pantry item that is running low to the list, linked to the pantry.")
            .Produces<LowStockImportResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{groceryListId:guid}/put-aways", PutAwayGroceryListAsync)
            .WithName("PutAwayGroceryList")
            .WithSummary("Restock the pantry from the ticked items and remove them from the list.")
            .Produces<PutAwayResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> GetGroceryListsAsync(
        Guid householdId,
        IGetGroceryListsQuery query,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20,
        string? status = null)
    {
        var result = await query.ExecuteAsync(new GetGroceryListsRequest(householdId, new PagedRequest(page, pageSize), status), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> GetGroceryListByIdAsync(
        Guid householdId,
        Guid groceryListId,
        IGetGroceryListByIdQuery query,
        CancellationToken cancellationToken)
    {
        var result = await query.ExecuteAsync(new GroceryListKey(householdId, groceryListId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> CreateGroceryListAsync(
        Guid householdId,
        CreateGroceryListRequest request,
        ICreateGroceryListService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new CreateGroceryListCommand(householdId, request), cancellationToken);
        return result.IsSuccess
            ? Results.CreatedAtRoute("GetGroceryListById", new { householdId, groceryListId = result.Value.Id }, result.Value)
            : result.ToProblem();
    }

    private static async Task<IResult> UpdateGroceryListAsync(
        Guid householdId,
        Guid groceryListId,
        UpdateGroceryListRequest request,
        IUpdateGroceryListService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new UpdateGroceryListCommand(new GroceryListKey(householdId, groceryListId), request),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> SetGroceryListShopperAsync(
        Guid householdId,
        Guid groceryListId,
        SetGroceryListShopperRequest request,
        ISetGroceryListShopperService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new SetGroceryListShopperCommand(new GroceryListKey(householdId, groceryListId), request),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> SetGroceryListStatusAsync(
        Guid householdId,
        Guid groceryListId,
        SetGroceryListStatusRequest request,
        ISetGroceryListStatusService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new SetGroceryListStatusCommand(new GroceryListKey(householdId, groceryListId), request),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> ImportLowStockItemsAsync(
        Guid householdId,
        Guid groceryListId,
        IImportLowStockItemsService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new GroceryListKey(householdId, groceryListId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> PutAwayGroceryListAsync(
        Guid householdId,
        Guid groceryListId,
        IPutAwayGroceryListService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new GroceryListKey(householdId, groceryListId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> DeleteGroceryListAsync(
        Guid householdId,
        Guid groceryListId,
        IDeleteGroceryListService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new GroceryListKey(householdId, groceryListId), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.ToProblem();
    }
}
