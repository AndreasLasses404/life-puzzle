using LifePuzzle.Contracts.Months;

namespace LifePuzzle.Application.Services.CreateMonth;

public sealed record CreateMonthCommand(Guid HouseholdId, CreateMonthRequest Body);
