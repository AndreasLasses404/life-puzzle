using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Contracts.Pantry;
using LifePuzzle.IntegrationTests.Auth;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace LifePuzzle.IntegrationTests.Realtime;

public class HouseholdHubTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _owner;

    public HouseholdHubTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _owner = factory.CreateClient();
    }

    [Fact]
    public async Task Member_ReceivesItemChangesMadeByAnotherMember()
    {
        var household = await _owner.CreateHouseholdAsync();
        var list = await _owner.CreateGroceryListAsync(household.Id);
        await _owner.InviteAsync(household.Id, TestUser.Wife.Email);
        await _factory.CreateClientFor(TestUser.Wife).AcceptAllInvitationsAsync();

        await using var wife = await ConnectAsync(TestUser.Wife);
        var created = Receive<GroceryItemResponse>(wife, "GroceryItemCreated");
        var deleted = Receive<GroceryItemDeletedEvent>(wife, "GroceryItemDeleted");
        await wife.InvokeAsync("JoinHousehold", household.Id);

        var item = await _owner.CreateGroceryItemAsync(household.Id, list.Id, "Milk");
        Assert.Equal(item, await created.WaitAsync(Timeout));

        await _owner.DeleteAsync($"/api/households/{household.Id}/grocery-lists/{list.Id}/items/{item.Id}");
        Assert.Equal(new GroceryItemDeletedEvent(household.Id, list.Id, item.Id), await deleted.WaitAsync(Timeout));
    }

    [Fact]
    public async Task Member_ReceivesGroceryListUpdated_WhenStatusChanges_ButNotForNoOps()
    {
        var household = await _owner.CreateHouseholdAsync();
        var list = await _owner.CreateGroceryListAsync(household.Id);
        await using var connection = await ConnectAsync(TestUser.Owner);
        var received = System.Threading.Channels.Channel.CreateUnbounded<GroceryListResponse>();
        connection.On<GroceryListResponse>("GroceryListUpdated", value => received.Writer.TryWrite(value));
        await connection.InvokeAsync("JoinHousehold", household.Id);
        using var cancellation = new CancellationTokenSource(Timeout);

        var done = await _owner.MarkGroceryListDoneAsync(household.Id, list.Id);
        var doneEvent = await received.Reader.ReadAsync(cancellation.Token);
        Assert.Equal((list.Id, "Done", household.MemberId), (doneEvent.Id, doneEvent.Status, doneEvent.CompletedByMemberId));
        Assert.Equal(done.CompletedAtUtc, doneEvent.CompletedAtUtc);

        // Setting Done again is a no-op, so the next event must be the one for the reopen, not for the repeat.
        await _owner.SetGroceryListStatusAsync(household.Id, list.Id, "Done");
        await _owner.SetGroceryListStatusAsync(household.Id, list.Id, "Active");
        var reopenEvent = await received.Reader.ReadAsync(cancellation.Token);
        Assert.Equal((list.Id, "Active", (Guid?)null), (reopenEvent.Id, reopenEvent.Status, reopenEvent.CompletedByMemberId));
        Assert.Null(reopenEvent.CompletedAtUtc);

        await _owner.SetGroceryListStatusAsync(household.Id, list.Id, "Active");
        await _owner.PutAsJsonAsync($"/api/households/{household.Id}/grocery-lists/{list.Id}", new UpdateGroceryListRequest { Name = "Renamed" });
        var renameEvent = await received.Reader.ReadAsync(cancellation.Token);
        Assert.Equal("Renamed", renameEvent.Name);
    }

    [Fact]
    public async Task Member_ReceivesItemMovesMadeByAnotherMember()
    {
        var household = await _owner.CreateHouseholdAsync();
        var list = await _owner.CreateGroceryListAsync(household.Id);
        var listUrl = $"/api/households/{household.Id}/grocery-lists/{list.Id}";
        var dairy = await ApiClientExtensions.ReadCreatedAsync<GroceryCategoryResponse>(
            await _owner.PostAsJsonAsync($"{listUrl}/categories", new CreateGroceryCategoryRequest { Name = "Dairy" }));
        var milk = await CreateItemAsync(listUrl, "Milk", "Dairy");
        await CreateItemAsync(listUrl, "Cheese", "Dairy");
        await _owner.InviteAsync(household.Id, TestUser.Wife.Email);
        await _factory.CreateClientFor(TestUser.Wife).AcceptAllInvitationsAsync();

        await using var wife = await ConnectAsync(TestUser.Wife);
        var reordered = Receive<GroceryItemsReorderedEvent>(wife, "GroceryItemsReordered");
        await wife.InvokeAsync("JoinHousehold", household.Id);

        var response = await _owner.PutAsJsonAsync(
            $"{listUrl}/items/{milk.Id}/position",
            new MoveGroceryItemRequest { CategoryId = dairy.Id, Position = 1 });

        var body = await ApiClientExtensions.ReadOkAsync<GroceryItemsReorderedEvent>(response);
        var pushed = await reordered.WaitAsync(Timeout);
        Assert.Equal((household.Id, list.Id), (pushed.HouseholdId, pushed.GroceryListId));
        Assert.Equal(["Cheese", "Milk"], pushed.Items.Select(i => i.Name));
        Assert.Equal([0, 1], pushed.Items.Select(i => i.Position));
        Assert.Equal(body.Items, pushed.Items);
    }

    [Fact]
    public async Task Member_ReceivesCategoryChanges_IncludingTheOneAnItemCreates()
    {
        var household = await _owner.CreateHouseholdAsync();
        var list = await _owner.CreateGroceryListAsync(household.Id);
        await using var connection = await ConnectAsync(TestUser.Owner);
        var created = Receive<GroceryCategoryResponse>(connection, "GroceryCategoryCreated");
        var reordered = Receive<GroceryCategoriesReorderedEvent>(connection, "GroceryCategoriesReordered");
        var deleted = Receive<GroceryCategoryDeletedEvent>(connection, "GroceryCategoryDeleted");
        await connection.InvokeAsync("JoinHousehold", household.Id);
        var url = $"/api/households/{household.Id}/grocery-lists/{list.Id}";

        var dairy = await ApiClientExtensions.ReadCreatedAsync<GroceryCategoryResponse>(
            await _owner.PostAsJsonAsync($"{url}/categories", new CreateGroceryCategoryRequest { Name = "Dairy" }));
        Assert.Equal(dairy, await created.WaitAsync(Timeout));

        // The category an item creates is announced like one added directly.
        created = Receive<GroceryCategoryResponse>(connection, "GroceryCategoryCreated");
        await _owner.PostAsJsonAsync($"{url}/items", new CreateGroceryItemRequest { Name = "Bread", Category = "Bakery" });
        var bakery = await created.WaitAsync(Timeout);
        Assert.Equal(("Bakery", 1, list.Id), (bakery.Name, bakery.Position, bakery.GroceryListId));

        await _owner.PutAsJsonAsync($"{url}/categories/order", new ReorderGroceryCategoriesRequest { CategoryIds = [bakery.Id, dairy.Id] });
        var order = await reordered.WaitAsync(Timeout);
        Assert.Equal((household.Id, list.Id), (order.HouseholdId, order.GroceryListId));
        Assert.Equal([bakery.Id, dairy.Id], order.Categories.Select(c => c.Id));

        await _owner.DeleteAsync($"{url}/categories/{dairy.Id}");
        Assert.Equal(new GroceryCategoryDeletedEvent(household.Id, list.Id, dairy.Id), await deleted.WaitAsync(Timeout));
    }

    [Fact]
    public async Task Member_ReceivesGroceryCategoryRename()
    {
        var household = await _owner.CreateHouseholdAsync();
        var list = await _owner.CreateGroceryListAsync(household.Id);
        var url = $"/api/households/{household.Id}/grocery-lists/{list.Id}";
        var dairy = await ApiClientExtensions.ReadCreatedAsync<GroceryCategoryResponse>(
            await _owner.PostAsJsonAsync($"{url}/categories", new CreateGroceryCategoryRequest { Name = "Dairy" }));
        await _owner.InviteAsync(household.Id, TestUser.Wife.Email);
        await _factory.CreateClientFor(TestUser.Wife).AcceptAllInvitationsAsync();
        await using var wife = await ConnectAsync(TestUser.Wife);
        var updated = Receive<GroceryCategoryResponse>(wife, "GroceryCategoryUpdated");
        await wife.InvokeAsync("JoinHousehold", household.Id);

        var response = await _owner.PutAsJsonAsync($"{url}/categories/{dairy.Id}", new UpdateGroceryCategoryRequest { Name = "Milk products" });

        var body = await ApiClientExtensions.ReadOkAsync<GroceryCategoryResponse>(response);
        var pushed = await updated.WaitAsync(Timeout);
        Assert.Equal(("Milk products", dairy.Id, list.Id), (pushed.Name, pushed.Id, pushed.GroceryListId));
        Assert.Equal(body, pushed);
    }

    [Fact]
    public async Task Member_ReceivesPantryAdjustments()
    {
        var household = await _owner.CreateHouseholdAsync();
        var eggs = await _owner.CreatePantryItemAsync(household.Id, "Eggs", 6m, lowStockThreshold: 2m);
        await using var connection = await ConnectAsync(TestUser.Owner);
        var updated = Receive<PantryItemResponse>(connection, "PantryItemUpdated");
        await connection.InvokeAsync("JoinHousehold", household.Id);

        await _owner.PostAsJsonAsync(
            $"/api/households/{household.Id}/pantry-items/{eggs.Id}/adjustments",
            new AdjustPantryItemRequest { Delta = -5m });

        var pushed = await updated.WaitAsync(Timeout);
        Assert.Equal((eggs.Id, 1m, true), (pushed.Id, pushed.Quantity, pushed.IsLowStock));
    }

    [Fact]
    public async Task Member_DoesNotReceiveOtherHouseholdsChanges()
    {
        var watched = await _owner.CreateHouseholdAsync();
        var other = await _owner.CreateHouseholdAsync();
        await using var connection = await ConnectAsync(TestUser.Owner);
        var created = Receive<GroceryListResponse>(connection, "GroceryListCreated");
        await connection.InvokeAsync("JoinHousehold", watched.Id);

        await _owner.CreateGroceryListAsync(other.Id, "Elsewhere");
        var mine = await _owner.CreateGroceryListAsync(watched.Id, "Mine");

        Assert.Equal(mine.Id, (await created.WaitAsync(Timeout)).Id);
    }

    [Fact]
    public async Task NonMember_CannotJoinHousehold()
    {
        var household = await _owner.CreateHouseholdAsync();
        await using var friend = await ConnectAsync(TestUser.Friend);

        await Assert.ThrowsAsync<HubException>(() => friend.InvokeAsync("JoinHousehold", household.Id));
    }

    [Fact]
    public async Task Negotiate_WithoutSignIn_ReturnsUnauthorized()
    {
        using var anonymous = _factory.CreateClient();
        anonymous.DefaultRequestHeaders.Remove(TestUser.HeaderName);

        var response = await anonymous.PostAsync("/hubs/households/negotiate?negotiateVersion=1", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CorsPreflight_ForHub_AllowsCredentialsAndSignalRHeaders()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/hubs/households/negotiate");
        request.Headers.Add("Origin", IntegrationTestWebAppFactory.AllowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,x-requested-with,x-signalr-user-agent");

        var response = await _owner.SendAsync(request);

        Assert.Equal(IntegrationTestWebAppFactory.AllowedOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
        Assert.Contains("x-signalr-user-agent", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Long polling, because the in-memory test server has no WebSocket handler for the SignalR client;
    /// each poll carries the test user header, just as a browser's polls carry the bearer token.
    /// </summary>
    private async Task<HubConnection> ConnectAsync(TestUser user)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, "/hubs/households"), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.Headers[TestUser.HeaderName] = user.ToHeader();
            })
            .Build();

        await connection.StartAsync();
        return connection;
    }

    private async Task<GroceryItemResponse> CreateItemAsync(string listUrl, string name, string category)
    {
        var response = await _owner.PostAsJsonAsync($"{listUrl}/items", new CreateGroceryItemRequest { Name = name, Category = category });
        return await ApiClientExtensions.ReadCreatedAsync<GroceryItemResponse>(response);
    }

    private static Task<T> Receive<T>(HubConnection connection, string eventName)
    {
        var received = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<T>(eventName, value => received.TrySetResult(value));
        return received.Task;
    }
}
