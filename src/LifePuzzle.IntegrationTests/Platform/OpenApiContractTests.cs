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

    private async Task<JsonElement> GetSchemaAsync(string name)
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        return document.GetProperty("components").GetProperty("schemas").GetProperty(name);
    }

    private static bool IsNullable(JsonElement property) =>
        property.TryGetProperty("nullable", out var nullable) && nullable.GetBoolean();
}
