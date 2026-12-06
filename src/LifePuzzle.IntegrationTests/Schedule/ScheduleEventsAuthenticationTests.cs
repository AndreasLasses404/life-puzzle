using System.Net;
using System.Net.Http.Json;
using LifePuzzle.IntegrationTests.Auth;

namespace LifePuzzle.IntegrationTests.Schedule;

public class ScheduleEventsAuthenticationTests : IClassFixture<RealAuthWebAppFactory>
{
    private readonly HttpClient _client;

    public ScheduleEventsAuthenticationTests(RealAuthWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task EveryRoute_WithoutAToken_Returns401()
    {
        var url = $"/api/households/{Guid.NewGuid()}/schedule-events";
        var itemUrl = $"{url}/{Guid.NewGuid()}";
        static JsonContent Body() => JsonContent.Create(new { title = "x", start = "2026-12-07T08:00:00", end = "2026-12-07T09:00:00" });

        var responses = new[]
        {
            await _client.GetAsync($"{url}?from=2026-12-01&to=2026-12-31"),
            await _client.GetAsync(itemUrl),
            await _client.PostAsync(url, Body()),
            await _client.PutAsync(itemUrl, Body()),
            await _client.DeleteAsync(itemUrl),
        };

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
    }
}
