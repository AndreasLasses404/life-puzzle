using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Contracts.Invitations;
using LifePuzzle.Contracts.Members;
using LifePuzzle.Contracts.Months;
using LifePuzzle.IntegrationTests.Auth;

namespace LifePuzzle.IntegrationTests.Invitations;

public class InvitationsEndpointsTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _owner;

    public InvitationsEndpointsTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _owner = factory.CreateClient();
    }

    [Fact]
    public async Task InviteAndAccept_InviteeSeesHouseholdAndCanAddExpense()
    {
        var household = await _owner.CreateHouseholdAsync();
        var invitee = NewUser();
        var inviteeClient = _factory.CreateClientFor(invitee);
        var invitation = await _owner.InviteAsync(household.Id, invitee.Email);

        var pending = await inviteeClient.GetFromJsonAsync<PagedResponse<MyInvitationResponse>>("/api/me/invitations");
        var mine = Assert.Single(pending!.Items);
        Assert.Equal(invitation.Id, mine.Id);
        Assert.Equal(household.Name, mine.HouseholdName);

        var accepted = await inviteeClient.PostAsync($"/api/me/invitations/{invitation.Id}/acceptance", content: null);
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);

        var households = await inviteeClient.GetFromJsonAsync<PagedResponse<HouseholdResponse>>("/api/households");
        var joined = Assert.Single(households!.Items);
        Assert.Equal(household.Id, joined.Id);
        Assert.Equal("Member", joined.Role);

        var members = await inviteeClient.GetFromJsonAsync<PagedResponse<MemberResponse>>($"/api/households/{household.Id}/members");
        var me = members!.Items.Single(m => m.Role == "Member");
        Assert.Equal(me.Id, joined.MemberId);
        var acceptedBody = await accepted.Content.ReadFromJsonAsync<HouseholdResponse>();
        Assert.Equal(me.Id, acceptedBody!.MemberId);
        var month = await _owner.CreateMonthAsync(household.Id, 2026, 12, 0m);
        await inviteeClient.CreateEntryAsync(household.Id, month.Id, "expenses", me.Id, "Groceries", 100m);
    }

    [Fact]
    public async Task Invite_LinkedToExistingMember_KeepsTheirEntries()
    {
        var household = await _owner.CreateHouseholdAsync();
        var placeholder = await _owner.CreateMemberAsync(household.Id, "Wife");
        var month = await _owner.CreateMonthAsync(household.Id, 2026, 12, 0m);
        await _owner.CreateEntryAsync(household.Id, month.Id, "incomes", placeholder.Id, "Salary", 30000m);
        var invitee = NewUser();
        await _owner.InviteAsync(household.Id, invitee.Email, placeholder.Id);

        var accepted = Assert.Single(await _factory.CreateClientFor(invitee).AcceptAllInvitationsAsync());
        Assert.Equal(placeholder.Id, accepted.MemberId);

        var members = await _owner.GetFromJsonAsync<PagedResponse<MemberResponse>>($"/api/households/{household.Id}/members");
        Assert.Equal(2, members!.TotalCount);
        Assert.True(members.Items.Single(m => m.Id == placeholder.Id).IsLinked);
        var detail = await _factory.CreateClientFor(invitee)
            .GetFromJsonAsync<MonthDetailResponse>($"/api/households/{household.Id}/months/{month.Id}");
        Assert.Contains(detail!.Incomes, i => i.MemberId == placeholder.Id);
    }

    [Fact]
    public async Task Accept_WithoutMemberId_JoinsAsAdultAndReturnsCurrency()
    {
        var household = await _owner.CreateHouseholdAsync();
        var invitee = NewUser();
        await _owner.InviteAsync(household.Id, invitee.Email);

        var accepted = Assert.Single(await _factory.CreateClientFor(invitee).AcceptAllInvitationsAsync());

        Assert.Equal("SEK", accepted.Currency);
        var member = await _owner.GetFromJsonAsync<MemberResponse>($"/api/households/{household.Id}/members/{accepted.MemberId}");
        Assert.Equal("Adult", member!.Kind);
    }

    [Fact]
    public async Task Accept_LinkedToChildMember_StaysChild()
    {
        var household = await _owner.CreateHouseholdAsync();
        var child = await _owner.CreateMemberAsync(household.Id, "Teen", "Child");
        var invitee = NewUser();
        await _owner.InviteAsync(household.Id, invitee.Email, child.Id);

        var accepted = Assert.Single(await _factory.CreateClientFor(invitee).AcceptAllInvitationsAsync());

        Assert.Equal(child.Id, accepted.MemberId);
        var member = await _owner.GetFromJsonAsync<MemberResponse>($"/api/households/{household.Id}/members/{child.Id}");
        Assert.True(member!.IsLinked);
        Assert.Equal("Child", member.Kind);
    }

    [Fact]
    public async Task Invite_WithGmailVariant_IsAccepted()
    {
        var household = await _owner.CreateHouseholdAsync();
        await _owner.InviteAsync(household.Id, "Friend.X+budget@GoogleMail.com");

        var joined = await _factory.CreateClientFor(new TestUser("fx-uid", "friendx@gmail.com", "FX")).AcceptAllInvitationsAsync();

        Assert.Contains(joined, h => h.Id == household.Id);
    }

    [Fact]
    public async Task InvitedUserNotOnAllowlist_CanJoinButNotCreate()
    {
        var household = await _owner.CreateHouseholdAsync();
        await _owner.InviteAsync(household.Id, TestUser.Friend.Email);
        var friend = _factory.CreateClientFor(TestUser.Friend);

        await friend.AcceptAllInvitationsAsync();

        Assert.Equal(HttpStatusCode.OK, (await friend.GetAsync($"/api/households/{household.Id}")).StatusCode);
        var create = await friend.PostAsJsonAsync("/api/households", new CreateHouseholdRequest { Name = "Mine" });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task DuplicateInvite_ReturnsConflict()
    {
        var household = await _owner.CreateHouseholdAsync();
        await _owner.InviteAsync(household.Id, "dup@example.com");

        var response = await PostInviteAsync(household.Id, "DUP@example.com");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task InviteExistingMemberEmail_ReturnsConflict()
    {
        var household = await _owner.CreateHouseholdAsync();

        var response = await PostInviteAsync(household.Id, TestUser.Owner.Email);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Invite_WithInvalidEmail_ReturnsBadRequest()
    {
        var household = await _owner.CreateHouseholdAsync();

        var response = await PostInviteAsync(household.Id, "not-an-email");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AcceptSomeoneElsesInvitation_ReturnsNotFound()
    {
        var household = await _owner.CreateHouseholdAsync();
        var invitation = await _owner.InviteAsync(household.Id, NewUser().Email);

        var response = await _factory.CreateClientFor(NewUser())
            .PostAsync($"/api/me/invitations/{invitation.Id}/acceptance", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task MemberCannotInvite_ReturnsForbidden()
    {
        var household = await _owner.CreateHouseholdAsync();
        var invitee = NewUser();
        await _owner.InviteAsync(household.Id, invitee.Email);
        var inviteeClient = _factory.CreateClientFor(invitee);
        await inviteeClient.AcceptAllInvitationsAsync();

        var response = await inviteeClient.PostAsJsonAsync(
            $"/api/households/{household.Id}/invitations",
            new CreateInvitationRequest { Email = "someone@example.com" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ListAndGetInvitations_ShowPendingInvitation()
    {
        var household = await _owner.CreateHouseholdAsync();
        var invitation = await _owner.InviteAsync(household.Id, "pending@example.com");

        var list = await _owner.GetFromJsonAsync<PagedResponse<InvitationResponse>>($"/api/households/{household.Id}/invitations");
        var single = await _owner.GetFromJsonAsync<InvitationResponse>($"/api/households/{household.Id}/invitations/{invitation.Id}");

        Assert.Equal(invitation.Id, Assert.Single(list!.Items).Id);
        Assert.Equal("pending@example.com", single!.Email);
    }

    [Fact]
    public async Task RevokeInvitation_ThenAccept_ReturnsNotFound()
    {
        var household = await _owner.CreateHouseholdAsync();
        var invitee = NewUser();
        var invitation = await _owner.InviteAsync(household.Id, invitee.Email);

        var revoke = await _owner.DeleteAsync($"/api/households/{household.Id}/invitations/{invitation.Id}");
        var accept = await _factory.CreateClientFor(invitee)
            .PostAsync($"/api/me/invitations/{invitation.Id}/acceptance", content: null);

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, accept.StatusCode);
    }

    private Task<HttpResponseMessage> PostInviteAsync(Guid householdId, string email) =>
        _owner.PostAsJsonAsync($"/api/households/{householdId}/invitations", new CreateInvitationRequest { Email = email });

    private static TestUser NewUser()
    {
        var id = Guid.NewGuid().ToString("N");
        return new TestUser($"uid-{id}", $"user-{id}@example.com", $"User {id[..6]}");
    }
}
