using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Households;

namespace LifePuzzle.Application.Services.UpdateHousehold;

public interface IUpdateHouseholdService : IService<UpdateHouseholdCommand, HouseholdResponse>
{
}
