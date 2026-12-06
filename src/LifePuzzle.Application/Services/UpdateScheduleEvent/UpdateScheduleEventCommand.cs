using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Schedule;

namespace LifePuzzle.Application.Services.UpdateScheduleEvent;

public sealed record UpdateScheduleEventCommand(ScheduleEventKey Key, UpdateScheduleEventRequest Body);
