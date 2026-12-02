using LifePuzzle.Domain.Exceptions;

namespace LifePuzzle.Domain.Common;

/// <summary>
/// Shared invariant checks for domain entities. Throws <see cref="DomainException"/> on violation.
/// </summary>
internal static class Guard
{
    public static string RequiredText(string? value, int maxLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{fieldName} cannot be empty.");
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainException($"{fieldName} cannot exceed {maxLength} characters.");
        }

        return trimmed;
    }
}
