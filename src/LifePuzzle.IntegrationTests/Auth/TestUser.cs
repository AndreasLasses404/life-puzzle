namespace LifePuzzle.IntegrationTests.Auth;

/// <summary>A signed-in user for integration tests, sent to <see cref="TestAuthHandler"/> in a request header.</summary>
public sealed record TestUser(string Uid, string Email, string Name)
{
    public const string HeaderName = "X-Test-User";

    /// <summary>On the household creator allowlist.</summary>
    public static readonly TestUser Owner = new("owner-uid", "owner@example.com", "Owner");

    /// <summary>On the household creator allowlist.</summary>
    public static readonly TestUser Wife = new("wife-uid", "wife@example.com", "Wife");

    /// <summary>Not on the household creator allowlist.</summary>
    public static readonly TestUser Friend = new("friend-uid", "friend@example.com", "Friend");

    public string ToHeader() => $"{Uid}|{Email}|{Name}";
}
