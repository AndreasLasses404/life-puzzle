using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Repositories;

namespace LifePuzzle.Application.Services.DeleteScheduleEvent;

public sealed class DeleteScheduleEventService(IScheduleEventRepository eventRepository, ScheduleEventWriteAccess writeAccess)
    : IDeleteScheduleEventService
{
    public async Task<Result<Unit>> ExecuteAsync(ScheduleEventKey request, CancellationToken cancellationToken)
    {
        var scheduleEvent = await eventRepository.GetAsync(request.HouseholdId, request.ScheduleEventId, cancellationToken);
        if (scheduleEvent is null)
        {
            return Result.Failure<Unit>(ScheduleEventErrors.NotFound(request.ScheduleEventId));
        }

        var access = await writeAccess.CheckAsync(request.HouseholdId, [scheduleEvent.MemberId], cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<Unit>(access.Error!);
        }

        eventRepository.Remove(scheduleEvent);
        try
        {
            await eventRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            // Already deleted by someone else in the meantime: the outcome is the same.
            return Result.Failure<Unit>(ScheduleEventErrors.NotFound(request.ScheduleEventId));
        }

        return Unit.Value;
    }
}
