using LifePuzzle.Api.Endpoints.HouseholdAccess;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetScheduleEventById;
using LifePuzzle.Application.Queries.GetScheduleEvents;
using LifePuzzle.Application.Services.CreateScheduleEvent;
using LifePuzzle.Application.Services.DeleteScheduleEvent;
using LifePuzzle.Application.Services.UpdateScheduleEvent;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Schedule;

namespace LifePuzzle.Api.Endpoints.Schedule;

public sealed class ScheduleEventEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/households/{householdId:guid}/schedule-events")
            .WithTags("Schedule")
            .RequireHouseholdMember();

        group.MapGet("/", GetScheduleEventsAsync)
            .WithName("GetScheduleEvents")
            .Produces<PagedResponse<ScheduleOccurrenceResponse>>(StatusCodes.Status200OK)
            .ProducesValidationProblem();

        group.MapGet("/{scheduleEventId:guid}", GetScheduleEventByIdAsync)
            .WithName("GetScheduleEventById")
            .Produces<ScheduleEventResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateScheduleEventAsync)
            .WithName("CreateScheduleEvent")
            .Produces<ScheduleEventResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPut("/{scheduleEventId:guid}", UpdateScheduleEventAsync)
            .WithName("UpdateScheduleEvent")
            .Produces<ScheduleEventResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{scheduleEventId:guid}", DeleteScheduleEventAsync)
            .WithName("DeleteScheduleEvent")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    // Every occurrence overlapping the days from..to (both inclusive, yyyy-MM-dd, at most 62 days), by start.
    // Repeat memberId to filter by member; household-wide events are always included.
    private static async Task<IResult> GetScheduleEventsAsync(
        Guid householdId,
        DateOnly from,
        DateOnly to,
        IGetScheduleEventsQuery query,
        CancellationToken cancellationToken,
        Guid[]? memberId = null,
        int page = 1,
        int pageSize = 20)
    {
        var result = await query.ExecuteAsync(
            new GetScheduleEventsRequest(householdId, from, to, memberId ?? [], new PagedRequest(page, pageSize)),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> GetScheduleEventByIdAsync(
        Guid householdId,
        Guid scheduleEventId,
        IGetScheduleEventByIdQuery query,
        CancellationToken cancellationToken)
    {
        var result = await query.ExecuteAsync(new ScheduleEventKey(householdId, scheduleEventId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> CreateScheduleEventAsync(
        Guid householdId,
        CreateScheduleEventRequest request,
        ICreateScheduleEventService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new CreateScheduleEventCommand(householdId, request), cancellationToken);
        return result.IsSuccess
            ? Results.CreatedAtRoute("GetScheduleEventById", new { householdId, scheduleEventId = result.Value.Id }, result.Value)
            : result.ToProblem();
    }

    private static async Task<IResult> UpdateScheduleEventAsync(
        Guid householdId,
        Guid scheduleEventId,
        UpdateScheduleEventRequest request,
        IUpdateScheduleEventService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(
            new UpdateScheduleEventCommand(new ScheduleEventKey(householdId, scheduleEventId), request),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> DeleteScheduleEventAsync(
        Guid householdId,
        Guid scheduleEventId,
        IDeleteScheduleEventService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new ScheduleEventKey(householdId, scheduleEventId), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.ToProblem();
    }
}
