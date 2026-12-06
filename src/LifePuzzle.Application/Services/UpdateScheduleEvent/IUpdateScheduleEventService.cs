using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Schedule;

namespace LifePuzzle.Application.Services.UpdateScheduleEvent;

public interface IUpdateScheduleEventService : IService<UpdateScheduleEventCommand, ScheduleEventResponse>
{
}
