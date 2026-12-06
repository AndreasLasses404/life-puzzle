using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Schedule;
using LifePuzzle.Domain.Schedule;

namespace LifePuzzle.Application.Queries.GetScheduleEvents;

public sealed class GetScheduleEventsQuery(IScheduleEventRepository eventRepository) : IGetScheduleEventsQuery
{
    /// <summary>The longest range a client may ask for: <c>to - from</c> in days.</summary>
    public const int MaxSpanDays = 61;

    public async Task<Result<PagedResponse<ScheduleOccurrenceResponse>>> ExecuteAsync(
        GetScheduleEventsRequest request,
        CancellationToken cancellationToken)
    {
        if (request.To < request.From)
        {
            return Failure("'to' cannot be before 'from'.");
        }

        if (request.To.DayNumber - request.From.DayNumber > MaxSpanDays)
        {
            return Failure($"The range cannot span more than {MaxSpanDays + 1} days.");
        }

        if (request.From.Year < ScheduleEvent.MinYear || request.To.Year > ScheduleEvent.MaxYear)
        {
            return Failure($"'from' and 'to' must be in the years {ScheduleEvent.MinYear}-{ScheduleEvent.MaxYear}.");
        }

        var rangeStart = request.From.ToDateTime(TimeOnly.MinValue);
        var rangeEnd = request.To.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var candidates = await eventRepository.GetCandidatesAsync(
            request.HouseholdId,
            rangeStart,
            rangeEnd,
            request.MemberIds,
            cancellationToken);

        var occurrences = candidates
            .SelectMany(scheduleEvent => ScheduleOccurrenceExpander.Expand(scheduleEvent, rangeStart, rangeEnd))
            .OrderBy(o => o.Start)
            .ThenBy(o => o.End)
            .ThenBy(o => o.Title, StringComparer.Ordinal)
            .ThenBy(o => o.ScheduleEventId)
            .ToList();

        var paging = request.Paging;
        var items = occurrences.Skip(paging.SkipCount).Take(paging.NormalizedPageSize).ToList();
        return new PagedResponse<ScheduleOccurrenceResponse>(
            items.Select(o => o.ToResponse()).ToList(),
            paging.NormalizedPage,
            paging.NormalizedPageSize,
            occurrences.Count);
    }

    private static Result<PagedResponse<ScheduleOccurrenceResponse>> Failure(string reason) =>
        Result.Failure<PagedResponse<ScheduleOccurrenceResponse>>(ScheduleEventErrors.InvalidRange(reason));
}
