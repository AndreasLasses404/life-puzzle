namespace LifePuzzle.IntegrationTests.Auth;

/// <summary>Runs the API with its real Firebase token validation instead of the test scheme.</summary>
public sealed class RealAuthWebAppFactory : IntegrationTestWebAppFactory
{
    protected override bool UseTestAuthentication => false;
}
