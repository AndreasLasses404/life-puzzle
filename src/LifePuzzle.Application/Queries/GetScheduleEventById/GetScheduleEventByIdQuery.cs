using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Schedule;

namespace LifePuzzle.Application.Queries.GetScheduleEventById;

public sealed class GetScheduleEventByIdQuery(IScheduleEventRepository eventRepository) : IGetScheduleEventByIdQuery
{
    public async Task<Result<ScheduleEventResponse>> ExecuteAsync(ScheduleEventKey request, CancellationToken cancellationToken)
    {
        var scheduleEvent = await eventRepository.GetAsync(request.HouseholdId, request.ScheduleEventId, cancellationToken);
        return scheduleEvent is null
            ? Result.Failure<ScheduleEventResponse>(ScheduleEventErrors.NotFound(request.ScheduleEventId))
            : scheduleEvent.ToResponse();
    }
}
