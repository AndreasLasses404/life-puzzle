using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Schedule;
using LifePuzzle.Domain.Schedule;

namespace LifePuzzle.Application.Services.CreateScheduleEvent;

public sealed class CreateScheduleEventService(
    IScheduleEventRepository eventRepository,
    IMemberRepository memberRepository,
    ICurrentUser currentUser) : ICreateScheduleEventService
{
    public async Task<Result<ScheduleEventResponse>> ExecuteAsync(CreateScheduleEventCommand request, CancellationToken cancellationToken)
    {
        var body = request.Body;
        var days = ScheduleEventRules.Validate(body.Start, body.End, body.IsAllDay, body.RepeatDays, body.RepeatUntil, Guid.Parse(currentUser.UserId), body.MemberId ?? null);
        if (days.IsFailure)
        {
            return Result.Failure<ScheduleEventResponse>(days.Error!);
        }

        if (body.MemberId is { } memberId
            && !(await memberRepository.GetIdsAsync(request.HouseholdId, cancellationToken)).Contains(memberId))
        {
            return Result.Failure<ScheduleEventResponse>(ScheduleEventErrors.InvalidMember(memberId));
        }

        var caller = await memberRepository.GetMembershipAsync(request.HouseholdId, currentUser.UserId, cancellationToken);
        if (caller is null)
        {
            return Result.Failure<ScheduleEventResponse>(HouseholdErrors.NotFound(request.HouseholdId));
        }

        var scheduleEvent = ScheduleEvent.Create(
            request.HouseholdId,
            body.Title,
            body.MemberId,
            caller.MemberId,
            body.Start,
            body.End,
            body.IsAllDay,
            days.Value,
            body.RepeatUntil);
        eventRepository.Add(scheduleEvent);
        await eventRepository.SaveChangesAsync(cancellationToken);

        return scheduleEvent.ToResponse();
    }
}
