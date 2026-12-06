using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Schedule;

namespace LifePuzzle.Application.Queries.GetScheduleEventById;

public interface IGetScheduleEventByIdQuery : IQuery<ScheduleEventKey, ScheduleEventResponse>
{
}
