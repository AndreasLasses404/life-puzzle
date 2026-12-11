using LifePuzzle.Api.Endpoints.HouseholdAccess;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetMonthById;
using LifePuzzle.Application.Queries.GetMonthSettlement;
using LifePuzzle.Application.Queries.GetMonths;
using LifePuzzle.Application.Services.CreateMonth;
using LifePuzzle.Application.Services.CreateNextMonth;
using LifePuzzle.Application.Services.DeleteMonth;
using LifePuzzle.Application.Services.SetMonthStatus;
using LifePuzzle.Application.Services.UpdateMonth;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Contracts.Settlements;

namespace LifePuzzle.Api.Endpoints.Months;

public sealed class MonthEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/households/{householdId:guid}/months")
            .WithTags("Months")
            .RequireHouseholdMember();

        group.MapGet("/", GetMonthsAsync)
            .WithName("GetMonths")
            .Produces<PagedResponse<MonthListItemResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{monthId:guid}", GetMonthByIdAsync)
            .WithName("GetMonthById")
            .Produces<MonthDetailResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{monthId:guid}/settlement", GetMonthSettlementAsync)
            .WithName("GetMonthSettlement")
            .Produces<SettlementResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateMonthAsync)
            .WithName("CreateMonth")
            .Produces<MonthResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/next", CreateNextMonthAsync)
            .WithName("CreateNextMonth")
            .Produces<MonthResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{monthId:guid}", UpdateMonthAsync)
            .WithName("UpdateMonth")
            .Produces<MonthResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{monthId:guid}/status", SetMonthStatusAsync)
            .WithName("SetMonthStatus")
            .Produces<MonthResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{monthId:guid}", DeleteMonthAsync)
            .WithName("DeleteMonth")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> GetMonthsAsync(
        Guid householdId,
        IGetMonthsQuery query,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20)
    {
        var result = await query.ExecuteAsync(new GetMonthsRequest(householdId, new PagedRequest(page, pageSize)), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> GetMonthByIdAsync(
        Guid householdId,
        Guid monthId,
        IGetMonthByIdQuery query,
        CancellationToken cancellationToken)
    {
        var result = await query.ExecuteAsync(new MonthKey(householdId, monthId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> GetMonthSettlementAsync(
        Guid householdId,
        Guid monthId,
        IGetMonthSettlementQuery query,
        CancellationToken cancellationToken)
    {
        var result = await query.ExecuteAsync(new MonthKey(householdId, monthId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> CreateMonthAsync(
        Guid householdId,
        CreateMonthRequest request,
        ICreateMonthService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new CreateMonthCommand(householdId, request), cancellationToken);
        return result.IsSuccess
            ? Results.CreatedAtRoute("GetMonthById", new { householdId, monthId = result.Value.Id }, result.Value)
            : result.ToProblem();
    }

    private static async Task<IResult> CreateNextMonthAsync(
        Guid householdId,
        ICreateNextMonthService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new CreateNextMonthCommand(householdId), cancellationToken);
        return result.IsSuccess
            ? Results.CreatedAtRoute("GetMonthById", new { householdId, monthId = result.Value.Id }, result.Value)
            : result.ToProblem();
    }

    private static async Task<IResult> SetMonthStatusAsync(
        Guid householdId,
        Guid monthId,
        SetMonthStatusRequest request,
        ISetMonthStatusService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new SetMonthStatusCommand(new MonthKey(householdId, monthId), request), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> UpdateMonthAsync(
        Guid householdId,
        Guid monthId,
        UpdateMonthRequest request,
        IUpdateMonthService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new UpdateMonthCommand(new MonthKey(householdId, monthId), request), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> DeleteMonthAsync(
        Guid householdId,
        Guid monthId,
        IDeleteMonthService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new MonthKey(householdId, monthId), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.ToProblem();
    }
}
