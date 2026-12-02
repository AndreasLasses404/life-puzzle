namespace LifePuzzle.Application.Common;

/// <summary>
/// Placeholder "no value" type for an <see cref="IService{TRequest,TResponse}"/> whose
/// write operation has nothing meaningful to return (e.g. a delete).
/// </summary>
public readonly record struct Unit
{
    public static readonly Unit Value = new();
}
