namespace LifePuzzle.UnitTests;

/// <summary>A clock that always reports the same instant.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
