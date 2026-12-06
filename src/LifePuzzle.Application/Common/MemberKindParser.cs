using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Common;

/// <summary>Reads the optional <c>kind</c> request string; the request validation has already limited it to "Adult" or "Child".</summary>
public static class MemberKindParser
{
    public static MemberKind ParseOrDefault(string? kind, MemberKind fallback) =>
        kind is null ? fallback : Enum.Parse<MemberKind>(kind);
}
