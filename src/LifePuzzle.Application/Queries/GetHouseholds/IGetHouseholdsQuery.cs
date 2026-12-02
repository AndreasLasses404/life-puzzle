using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Households;

namespace LifePuzzle.Application.Queries.GetHouseholds;

public interface IGetHouseholdsQuery : IQuery<PagedRequest, PagedResponse<HouseholdResponse>>
{
}
