namespace LifePuzzle.Application.Common.Exceptions;

/// <summary>
/// Saving lost a race with another request: a unique constraint was violated or a row changed or disappeared
/// in the meantime. Infrastructure translates provider exceptions into this so Application can decide what the
/// conflict means without knowing about EF Core or PostgreSQL.
/// </summary>
public sealed class PersistenceConflictException(string message, Exception innerException)
    : Exception(message, innerException);
