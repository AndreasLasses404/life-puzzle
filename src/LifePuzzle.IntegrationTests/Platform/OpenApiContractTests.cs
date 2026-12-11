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

    [Fact]
    public async Task SwaggerDocument_MemberKind_IsRequiredInTheResponseAndOptionalInTheRequests()
    {
        var response = await GetSchemaAsync("MemberResponse");
        var required = response.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("kind", required);
        Assert.False(IsNullable(response.GetProperty("properties").GetProperty("kind")));

        foreach (var name in new[] { "CreateMemberRequest", "UpdateMemberRequest" })
        {
            var request = await GetSchemaAsync(name);
            Assert.True(request.GetProperty("properties").TryGetProperty("kind", out _));
            Assert.False(HasRequired(request, "kind"));
        }
    }

    [Fact]
    public async Task SwaggerDocument_HouseholdCurrency_IsRequiredInTheResponseAndOptionalInTheRequests()
    {
        var response = await GetSchemaAsync("HouseholdResponse");
        var required = response.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("currency", required);
        Assert.False(IsNullable(response.GetProperty("properties").GetProperty("currency")));

        foreach (var name in new[] { "CreateHouseholdRequest", "UpdateHouseholdRequest" })
        {
            var request = await GetSchemaAsync(name);
            var currency = request.GetProperty("properties").GetProperty("currency");
            Assert.False(HasRequired(request, "currency"));
            Assert.Equal("^[A-Z]{3}$", currency.GetProperty("pattern").GetString());
        }
    }

    [Theory]
    [InlineData("MonthResponse")]
    [InlineData("MonthDetailResponse")]
    [InlineData("MonthListItemResponse")]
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
    public async Task SwaggerDocument_MonthListItemSettlement_IsRequiredAndNotNullable()
    {
        var item = await GetSchemaAsync("MonthListItemResponse");

        var required = item.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("settlement", required);
        Assert.False(IsNullable(item.GetProperty("properties").GetProperty("settlement")));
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

    [Fact]
    public async Task SwaggerDocument_ScheduleEventResponse_RequiredAndNullableFields()
    {
        var schema = await GetSchemaAsync("ScheduleEventResponse");

        var required = schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        var properties = schema.GetProperty("properties");
        foreach (var name in new[] { "id", "householdId", "title", "start", "end", "isAllDay", "repeatDays", "createdAtUtc" })
        {
            Assert.Contains(name, required);
            Assert.False(IsNullable(properties.GetProperty(name)), name);
        }

        foreach (var name in new[] { "memberId", "createdByMemberId", "repeatUntil", "updatedAtUtc" })
        {
            Assert.DoesNotContain(name, required);
            Assert.True(IsNullable(properties.GetProperty(name)), name);
        }

        Assert.Equal("array", properties.GetProperty("repeatDays").GetProperty("type").GetString());
        Assert.Equal("date-time", properties.GetProperty("start").GetProperty("format").GetString());
    }

    [Fact]
    public async Task SwaggerDocument_ScheduleOccurrenceResponse_RequiredAndNullableFields()
    {
        var schema = await GetSchemaAsync("ScheduleOccurrenceResponse");

        var required = schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        var properties = schema.GetProperty("properties");
        foreach (var name in new[] { "scheduleEventId", "title", "isAllDay", "start", "end", "isRecurring" })
        {
            Assert.Contains(name, required);
            Assert.False(IsNullable(properties.GetProperty(name)), name);
        }

        Assert.DoesNotContain("memberId", required);
        Assert.True(IsNullable(properties.GetProperty("memberId")));
    }

    [Theory]
    [InlineData("CreateScheduleEventRequest")]
    [InlineData("UpdateScheduleEventRequest")]
    public async Task SwaggerDocument_ScheduleEventRequests_RequireATitle(string schemaName)
    {
        var schema = await GetSchemaAsync(schemaName);

        var required = schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("title", required);
        Assert.Equal(200, schema.GetProperty("properties").GetProperty("title").GetProperty("maxLength").GetInt32());
    }

    [Fact]
    public async Task SwaggerDocument_ScheduleEventsList_DocumentsMemberIdAsAnArrayAndRequiresFromAndTo()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var list = document.GetProperty("paths")
            .GetProperty("/api/households/{householdId}/schedule-events")
            .GetProperty("get");

        var parameters = list.GetProperty("parameters").EnumerateArray().ToDictionary(p => p.GetProperty("name").GetString()!);
        Assert.Equal("array", parameters["memberId"].GetProperty("schema").GetProperty("type").GetString());
        Assert.True(parameters["from"].GetProperty("required").GetBoolean());
        Assert.True(parameters["to"].GetProperty("required").GetBoolean());
    }

    [Fact]
    public async Task SwaggerDocument_GroceryItemCategory_IsOptionalAndNullable()
    {
        var schema = await GetSchemaAsync("GroceryItemResponse");

        var required = schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.DoesNotContain("category", required);
        Assert.True(IsNullable(schema.GetProperty("properties").GetProperty("category")));
    }

    [Theory]
    [InlineData("GroceryListResponse")]
    [InlineData("GroceryListDetailResponse")]
    public async Task SwaggerDocument_GroceryListShopperMemberId_IsOptionalAndNullable(string schemaName)
    {
        var schema = await GetSchemaAsync(schemaName);

        var required = schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.DoesNotContain("shopperMemberId", required);
        Assert.True(IsNullable(schema.GetProperty("properties").GetProperty("shopperMemberId")));
    }

    [Theory]
    [InlineData("GroceryListResponse")]
    [InlineData("GroceryListDetailResponse")]
    public async Task SwaggerDocument_GroceryListStatusFields_AreDocumented(string schemaName)
    {
        var schema = await GetSchemaAsync(schemaName);

        var required = schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        var properties = schema.GetProperty("properties");
        Assert.Contains("status", required);
        Assert.False(IsNullable(properties.GetProperty("status")));
        Assert.DoesNotContain("completedAtUtc", required);
        Assert.True(IsNullable(properties.GetProperty("completedAtUtc")));
        Assert.DoesNotContain("completedByMemberId", required);
        Assert.True(IsNullable(properties.GetProperty("completedByMemberId")));
    }

    [Fact]
    public async Task SwaggerDocument_SetGroceryListStatusRequest_RequiresStatus()
    {
        var request = await GetSchemaAsync("SetGroceryListStatusRequest");

        var required = request.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("status", required);
    }

    [Fact]
    public async Task SwaggerDocument_GroceryListStatusPathAndFilter_AreDocumented()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var paths = document.GetProperty("paths");

        Assert.True(paths
            .GetProperty("/api/households/{householdId}/grocery-lists/{groceryListId}/status")
            .TryGetProperty("put", out _));
        var list = paths.GetProperty("/api/households/{householdId}/grocery-lists").GetProperty("get");
        Assert.Contains(list.GetProperty("parameters").EnumerateArray(), p => p.GetProperty("name").GetString() == "status");
    }

    [Fact]
    public async Task SwaggerDocument_GroceryCategoryPaths_Exist()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var paths = document.GetProperty("paths");
        const string categories = "/api/households/{householdId}/grocery-lists/{groceryListId}/categories";

        Assert.True(paths.GetProperty(categories).TryGetProperty("post", out _));
        Assert.True(paths.GetProperty(categories + "/order").TryGetProperty("put", out _));
        var byId = paths.GetProperty(categories + "/{categoryId}");
        Assert.True(byId.TryGetProperty("get", out _));
        Assert.True(byId.TryGetProperty("delete", out _));
    }

    [Fact]
    public async Task SwaggerDocument_GroceryListDetail_RequiresCategories()
    {
        var schema = await GetSchemaAsync("GroceryListDetailResponse");

        var required = schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("categories", required);
        Assert.Equal("array", schema.GetProperty("properties").GetProperty("categories").GetProperty("type").GetString());
    }

    [Fact]
    public async Task SwaggerDocument_GroceryListShopperPath_HasAPutOperation()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var paths = document.GetProperty("paths");

        Assert.True(paths
            .GetProperty("/api/households/{householdId}/grocery-lists/{groceryListId}/shopper")
            .TryGetProperty("put", out _));
    }

    [Fact]
    public async Task SwaggerDocument_GroceryItemPosition_IsRequiredAndNotNullable()
    {
        var schema = await GetSchemaAsync("GroceryItemResponse");

        var required = schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("position", required);
        Assert.False(IsNullable(schema.GetProperty("properties").GetProperty("position")));
    }

    [Fact]
    public async Task SwaggerDocument_MoveGroceryItem_HasAPutOperationWithRequestAndEventSchemas()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var operation = document.GetProperty("paths")
            .GetProperty("/api/households/{householdId}/grocery-lists/{groceryListId}/items/{groceryItemId}/position")
            .GetProperty("put");
        var request = await GetSchemaAsync("MoveGroceryItemRequest");
        var reordered = await GetSchemaAsync("GroceryItemsReorderedEvent");

        Assert.Equal("MoveGroceryItem", operation.GetProperty("operationId").GetString());
        Assert.False(string.IsNullOrWhiteSpace(operation.GetProperty("summary").GetString()));
        Assert.False(HasRequired(request, "categoryId"));
        Assert.True(IsNullable(request.GetProperty("properties").GetProperty("categoryId")));
        Assert.Equal(0, request.GetProperty("properties").GetProperty("position").GetProperty("minimum").GetInt32());
        var required = reordered.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("householdId", required);
        Assert.Contains("groceryListId", required);
        Assert.Contains("items", required);
    }

    private async Task<JsonElement> GetSchemaAsync(string name)
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        return document.GetProperty("components").GetProperty("schemas").GetProperty(name);
    }

    private static bool HasRequired(JsonElement schema, string name) =>
        schema.TryGetProperty("required", out var required)
        && required.EnumerateArray().Any(e => e.GetString() == name);

    private static bool IsNullable(JsonElement property) =>
        property.TryGetProperty("nullable", out var nullable) && nullable.GetBoolean();
}
