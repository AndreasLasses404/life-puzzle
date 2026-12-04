using System.Security.Claims;

namespace LifePuzzle.Api.Authentication;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The Firebase user id (token <c>sub</c>), or null when the principal has none.</summary>
    public static string? FindUserId(this ClaimsPrincipal user) =>
        user.FindFirst("sub")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
}
