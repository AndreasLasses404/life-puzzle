using System.Net;
using System.Net.Http.Headers;

namespace LifePuzzle.IntegrationTests.Auth;

public class RealAuthenticationTests : IClassFixture<RealAuthWebAppFactory>
{
    private readonly HttpClient _client;

    public RealAuthenticationTests(RealAuthWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Request_WithoutToken_Returns401()
    {
        var response = await _client.GetAsync("/api/households");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Request_WithInvalidToken_Returns401()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/households");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Health_WithoutToken_Returns200()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

public class TestAuthenticationTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;

    public TestAuthenticationTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Request_FromClientWithoutUserHeader_Returns401()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Remove(TestUser.HeaderName);

        var response = await client.GetAsync("/api/households");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Request_AsSignedInUser_Succeeds()
    {
        var response = await _factory.CreateClientFor(TestUser.Friend).GetAsync("/api/households");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
