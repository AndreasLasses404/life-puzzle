namespace LifePuzzle.Domain.Exceptions;

/// <summary>
/// Thrown when an operation would violate an invariant of a domain entity.
/// Application services are expected to validate inputs before reaching the domain,
/// so this represents a programming error rather than an expected failure path.
/// </summary>
public sealed class DomainException : Exception
{
    public DomainException(string message)
        : base(message)
    {
    }
}
