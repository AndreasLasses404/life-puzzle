namespace LifePuzzle.Application.Common;

/// <summary>The signed-in user making the current request.</summary>
public interface ICurrentUser
{
    /// <summary>The Firebase user id (token <c>sub</c>).</summary>
    string UserId { get; }

    /// <summary>The user's email, normalized with <c>EmailAddress.Normalize</c>.</summary>
    string Email { get; }

    bool EmailVerified { get; }

    /// <summary>The token's <c>name</c>, or the part of the email before '@'.</summary>
    string DisplayName { get; }
}
