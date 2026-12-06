using System.Net.Http.Json;
using System.Text.Json;

namespace LifePuzzle.IntegrationTests.Platform;

public class OpenApiContractTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly HttpClient _client;

    public OpenApiContractTests(IntegrationTestWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task SwaggerDocument_NonNullableProperties_AreRequiredAndNotNullable()
    {
        var entry = await GetSchemaAsync("MonthEntryResponse");

        var required = entry.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("description", required);
        Assert.Contains("amount", required);
        Assert.Contains("memberId", required);
        Assert.DoesNotContain("updatedAtUtc", required);

        var properties = entry.GetProperty("properties");
        Assert.False(IsNullable(properties.GetProperty("description")));
        Assert.True(IsNullable(properties.GetProperty("updatedAtUtc")));
    }

    [Fact]
    public async Task SwaggerDocument_HouseholdMemberId_IsRequiredAndNotNullable()
    {
        var household = await GetSchemaAsync("HouseholdResponse");

        var required = household.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("memberId", required);
        Assert.False(IsNullable(household.GetProperty("properties").GetProperty("memberId")));
    }

    [Theory]
    [InlineData("MonthResponse")]
    [InlineData("MonthDetailResponse")]
    public async Task SwaggerDocument_MonthStatusFields_AreDocumented(string schemaName)
    {
        var month = await GetSchemaAsync(schemaName);

        var required = month.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        var properties = month.GetProperty("properties");
        Assert.Contains("status", required);
        Assert.False(IsNullable(properties.GetProperty("status")));
        Assert.DoesNotContain("settledAtUtc", required);
        Assert.True(IsNullable(properties.GetProperty("settledAtUtc")));
        Assert.DoesNotContain("copiedFromMonthId", required);
        Assert.True(IsNullable(properties.GetProperty("copiedFromMonthId")));
    }

    [Fact]
    public async Task SwaggerDocument_SetMonthStatusRequest_RequiresStatus()
    {
        var request = await GetSchemaAsync("SetMonthStatusRequest");

        var required = request.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("status", required);
    }

    [Fact]
    public async Task SwaggerDocument_MonthRoutes_IncludeStatusAndNextMonth()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var paths = document.GetProperty("paths");
        var monthsPath = "/api/households/{householdId}/months";

        Assert.True(paths.GetProperty($"{monthsPath}/next").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty($"{monthsPath}/{{monthId}}/status").TryGetProperty("put", out _));
    }

    private async Task<JsonElement> GetSchemaAsync(string name)
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        return document.GetProperty("components").GetProperty("schemas").GetProperty(name);
    }

    private static bool IsNullable(JsonElement property) =>
        property.TryGetProperty("nullable", out var nullable) && nullable.GetBoolean();
}
