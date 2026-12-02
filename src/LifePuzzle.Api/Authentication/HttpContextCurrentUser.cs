using System.Security.Claims;
using LifePuzzle.Application.Common;
using LifePuzzle.Domain.Common;

namespace LifePuzzle.Api.Authentication;

public sealed class HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public string UserId => Claim("sub") ?? Claim(ClaimTypes.NameIdentifier) ?? throw NotSignedIn();

    public string Email => EmailAddress.Normalize(RawEmail);

    public bool EmailVerified => string.Equals(Claim("email_verified"), "true", StringComparison.OrdinalIgnoreCase);

    public string DisplayName
    {
        get
        {
            var name = Claim("name");
            return string.IsNullOrWhiteSpace(name) ? RawEmail.Split('@')[0] : name;
        }
    }

    private string RawEmail => Claim("email") ?? throw NotSignedIn();

    private string? Claim(string type)
    {
        var user = httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            throw NotSignedIn();
        }

        return user.FindFirst(type)?.Value;
    }

    private static InvalidOperationException NotSignedIn() =>
        new("The current user was read outside an authenticated request.");
}
