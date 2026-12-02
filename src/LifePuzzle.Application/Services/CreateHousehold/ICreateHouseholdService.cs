using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Households;

namespace LifePuzzle.Application.Services.CreateHousehold;

public interface ICreateHouseholdService : IService<CreateHouseholdRequest, HouseholdResponse>
{
}
