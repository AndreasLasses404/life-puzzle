using LifePuzzle.Api.Endpoints.HouseholdAccess;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetHouseholdById;
using LifePuzzle.Application.Queries.GetHouseholds;
using LifePuzzle.Application.Services.CreateHousehold;
using LifePuzzle.Application.Services.DeleteHousehold;
using LifePuzzle.Application.Services.UpdateHousehold;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Households;

namespace LifePuzzle.Api.Endpoints.Households;

public sealed class HouseholdEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/households").WithTags("Households");

        group.MapGet("/", GetHouseholdsAsync)
            .WithName("GetHouseholds")
            .Produces<PagedResponse<HouseholdResponse>>(StatusCodes.Status200OK);

        var household = group.MapGroup("/{householdId:guid}").RequireHouseholdMember();

        household.MapGet("", GetHouseholdByIdAsync)
            .WithName("GetHouseholdById")
            .Produces<HouseholdResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateHouseholdAsync)
            .WithName("CreateHousehold")
            .Produces<HouseholdResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem();

        household.MapPut("", UpdateHouseholdAsync)
            .WithName("UpdateHousehold")
            .RequireHouseholdOwner()
            .Produces<HouseholdResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        household.MapDelete("", DeleteHouseholdAsync)
            .WithName("DeleteHousehold")
            .RequireHouseholdOwner()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> GetHouseholdsAsync(
        IGetHouseholdsQuery query,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20)
    {
        var result = await query.ExecuteAsync(new PagedRequest(page, pageSize), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> GetHouseholdByIdAsync(
        Guid householdId,
        IGetHouseholdByIdQuery query,
        CancellationToken cancellationToken)
    {
        var result = await query.ExecuteAsync(householdId, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> CreateHouseholdAsync(
        CreateHouseholdRequest request,
        ICreateHouseholdService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(request, cancellationToken);
        return result.IsSuccess
            ? Results.CreatedAtRoute("GetHouseholdById", new { householdId = result.Value.Id }, result.Value)
            : result.ToProblem();
    }

    private static async Task<IResult> UpdateHouseholdAsync(
        Guid householdId,
        UpdateHouseholdRequest request,
        IUpdateHouseholdService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new UpdateHouseholdCommand(householdId, request), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> DeleteHouseholdAsync(
        Guid householdId,
        IDeleteHouseholdService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(householdId, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.ToProblem();
    }
}
