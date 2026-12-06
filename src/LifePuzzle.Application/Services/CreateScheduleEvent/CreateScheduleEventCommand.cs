using LifePuzzle.Contracts.Schedule;

namespace LifePuzzle.Application.Services.CreateScheduleEvent;

public sealed record CreateScheduleEventCommand(Guid HouseholdId, CreateScheduleEventRequest Body);
