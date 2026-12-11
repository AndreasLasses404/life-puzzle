using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Schedule;

namespace LifePuzzle.Application.Services.UpdateScheduleEvent;

public sealed class UpdateScheduleEventService(
    IScheduleEventRepository eventRepository,
    IMemberRepository memberRepository,
    ScheduleEventWriteAccess writeAccess)
    : IUpdateScheduleEventService
{
    public async Task<Result<ScheduleEventResponse>> ExecuteAsync(UpdateScheduleEventCommand request, CancellationToken cancellationToken)
    {
        var key = request.Key;
        var scheduleEvent = await eventRepository.GetAsync(key.HouseholdId, key.ScheduleEventId, cancellationToken);
        if (scheduleEvent is null)
        {
            return Result.Failure<ScheduleEventResponse>(ScheduleEventErrors.NotFound(key.ScheduleEventId));
        }

        var body = request.Body;
        var days = ScheduleEventRules.Validate(body.Start, body.End, body.IsAllDay, body.RepeatDays, body.RepeatUntil);
        if (days.IsFailure)
        {
            return Result.Failure<ScheduleEventResponse>(days.Error!);
        }

        if (body.MemberId is { } memberId
            && !(await memberRepository.GetIdsAsync(key.HouseholdId, cancellationToken)).Contains(memberId))
        {
            return Result.Failure<ScheduleEventResponse>(ScheduleEventErrors.InvalidMember(memberId));
        }

        // Both the member it was for and the one it is moved to.
        var access = await writeAccess.CheckAsync(key.HouseholdId, [scheduleEvent.MemberId, body.MemberId], cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<ScheduleEventResponse>(access.Error!);
        }

        scheduleEvent.Update(
            body.Title,
            body.MemberId,
            body.Start,
            body.End,
            body.IsAllDay,
            days.Value,
            body.RepeatUntil);
        try
        {
            await eventRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            // The event (or the member it is for) was deleted while we were updating it.
            return Result.Failure<ScheduleEventResponse>(ScheduleEventErrors.NotFound(key.ScheduleEventId));
        }

        return scheduleEvent.ToResponse();
    }
}
