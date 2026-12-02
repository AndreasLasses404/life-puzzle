using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Queries.GetHouseholdAccess;

namespace LifePuzzle.Api.Endpoints.HouseholdAccess;

/// <summary>
/// Runs the household access check for every endpoint under <c>/api/households/{householdId}</c>:
/// one role lookup per request; owner-only endpoints carry <see cref="RequireHouseholdOwnerAttribute"/>.
/// </summary>
public sealed class HouseholdAccessFilter : IEndpointFilter
{
    public const string RouteParameter = "householdId";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        if (!Guid.TryParse(httpContext.Request.RouteValues[RouteParameter]?.ToString(), out var householdId))
        {
            throw new InvalidOperationException(
                $"{nameof(HouseholdAccessFilter)} is applied to a route without a '{RouteParameter}' parameter.");
        }

        var ownerRequired = httpContext.GetEndpoint()?.Metadata.GetMetadata<RequireHouseholdOwnerAttribute>() is not null;
        var query = httpContext.RequestServices.GetRequiredService<IGetHouseholdAccessQuery>();
        var result = await query.ExecuteAsync(new HouseholdAccessRequest(householdId, ownerRequired), httpContext.RequestAborted);

        return result.IsSuccess ? await next(context) : result.ToProblem();
    }
}
