namespace LifePuzzle.Application.Common;

/// <summary>
/// A read-only operation backing exactly one GET endpoint. Implementations must not
/// mutate state; all business logic lives here, all data access is delegated to a repository.
/// </summary>
public interface IQuery<in TRequest, TResponse>
{
    Task<Result<TResponse>> ExecuteAsync(TRequest request, CancellationToken cancellationToken);
}
