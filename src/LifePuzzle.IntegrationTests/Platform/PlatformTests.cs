using System.Net;

namespace LifePuzzle.IntegrationTests.Platform;

public class PlatformTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly HttpClient _client;

    public PlatformTests(IntegrationTestWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CorsPreflight_FromAllowedOrigin_AllowsAuthorizationHeader()
    {
        var response = await _client.SendAsync(Preflight(IntegrationTestWebAppFactory.AllowedOrigin));

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        Assert.Equal(IntegrationTestWebAppFactory.AllowedOrigin, Assert.Single(origins));
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Headers", out var headers));
        Assert.Contains("authorization", string.Join(",", headers), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CorsPreflight_FromUnknownOrigin_HasNoAllowOrigin()
    {
        var response = await _client.SendAsync(Preflight("https://evil.example.com"));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/households");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");
        return request;
    }
}
