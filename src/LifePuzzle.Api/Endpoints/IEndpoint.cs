namespace LifePuzzle.Api.Endpoints;

/// <summary>
/// Implemented by one class per REST endpoint. Implementations are discovered and
/// registered automatically by <see cref="EndpointExtensions.MapEndpoints"/>.
/// </summary>
public interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}
