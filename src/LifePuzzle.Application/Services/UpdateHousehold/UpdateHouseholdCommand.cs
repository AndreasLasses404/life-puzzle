using LifePuzzle.Contracts.Households;

namespace LifePuzzle.Application.Services.UpdateHousehold;

public sealed record UpdateHouseholdCommand(Guid HouseholdId, UpdateHouseholdRequest Body);
