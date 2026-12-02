using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Households;

namespace LifePuzzle.Application.Queries.GetHouseholdById;

public interface IGetHouseholdByIdQuery : IQuery<Guid, HouseholdResponse>
{
}
