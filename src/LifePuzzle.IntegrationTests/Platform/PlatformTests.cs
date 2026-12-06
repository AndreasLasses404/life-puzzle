using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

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

    [Theory]
    [InlineData("?page=not-a-number")]
    [InlineData("?pageSize=")]
    public async Task Get_WithAnUnbindableQueryParameter_ReturnsBadRequestProblemDetails(string query)
    {
        var response = await _client.GetAsync("/api/households" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(StatusCodes.Status400BadRequest, problem?.Status);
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
