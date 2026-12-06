using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Schedule;

namespace LifePuzzle.Application.Queries.GetScheduleEvents;

public interface IGetScheduleEventsQuery : IQuery<GetScheduleEventsRequest, PagedResponse<ScheduleOccurrenceResponse>>
{
}
