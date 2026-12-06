using LifePuzzle.Application.Common;

namespace LifePuzzle.Application.Queries.GetScheduleEvents;

/// <param name="MemberIds">Only events for these members plus household-wide events; empty means every event.</param>
public sealed record GetScheduleEventsRequest(
    Guid HouseholdId,
    DateOnly From,
    DateOnly To,
    IReadOnlyCollection<Guid> MemberIds,
    PagedRequest Paging);
