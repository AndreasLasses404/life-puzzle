using LifePuzzle.Application.Common;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Households;

namespace LifePuzzle.Application.Queries.GetHouseholds;

public sealed class GetHouseholdsQuery(IHouseholdRepository householdRepository) : IGetHouseholdsQuery
{
    public async Task<Result<PagedResponse<HouseholdResponse>>> ExecuteAsync(PagedRequest request, CancellationToken cancellationToken)
    {
        var page = await householdRepository.GetPagedAsync(request.SkipCount, request.NormalizedPageSize, cancellationToken);
        return page.ToPagedResponse(request, HouseholdMapping.ToResponse);
    }
}
