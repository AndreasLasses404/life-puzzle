namespace LifePuzzle.Application.Common;

/// <summary>
/// A state-changing operation backing exactly one write endpoint (POST/PUT/PATCH/DELETE).
/// All business logic lives here, all data access is delegated to a repository.
/// </summary>
public interface IService<in TRequest, TResponse>
{
    Task<Result<TResponse>> ExecuteAsync(TRequest request, CancellationToken cancellationToken);
}
