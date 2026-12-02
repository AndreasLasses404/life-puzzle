using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;

namespace LifePuzzle.Api.Endpoints.HouseholdAccess;

public static class HouseholdAccessExtensions
{
    /// <summary>Every endpoint in the group requires the caller to be a member of the route's household.</summary>
    public static RouteGroupBuilder RequireHouseholdMember(this RouteGroupBuilder group)
    {
        group.AddEndpointFilter<HouseholdAccessFilter>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        return group;
    }

    /// <summary>The endpoint additionally requires the caller to be the household owner (403 otherwise).</summary>
    public static TBuilder RequireHouseholdOwner<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        return builder.WithMetadata(
            new RequireHouseholdOwnerAttribute(),
            new ProducesResponseTypeMetadata(
                StatusCodes.Status403Forbidden,
                typeof(ProblemDetails),
                ["application/problem+json"]));
    }
}
