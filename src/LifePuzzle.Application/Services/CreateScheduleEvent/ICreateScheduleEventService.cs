using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Schedule;

namespace LifePuzzle.Application.Services.CreateScheduleEvent;

public interface ICreateScheduleEventService : IService<CreateScheduleEventCommand, ScheduleEventResponse>
{
}
