using LifePuzzle.Api.Endpoints.HouseholdAccess;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetGroceryListById;
using LifePuzzle.Application.Queries.GetGroceryLists;
using LifePuzzle.Application.Services.CreateGroceryList;
using LifePuzzle.Application.Services.DeleteGroceryList;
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
            .Produces<PagedResponse<GroceryListResponse>>(StatusCodes.Status200OK);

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

        group.MapDelete("/{groceryListId:guid}", DeleteGroceryListAsync)
            .WithName("DeleteGroceryList")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> GetGroceryListsAsync(
        Guid householdId,
        IGetGroceryListsQuery query,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20)
    {
        var result = await query.ExecuteAsync(new GetGroceryListsRequest(householdId, new PagedRequest(page, pageSize)), cancellationToken);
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
