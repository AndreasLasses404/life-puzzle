using System.Net;
using System.Net.Http.Json;
using System.Text;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Schedule;
using LifePuzzle.Infrastructure.Persistence;
using LifePuzzle.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LifePuzzle.IntegrationTests.Schedule;

public class ScheduleEventsEndpointsTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _client;

    public ScheduleEventsEndpointsTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private static string Url(Guid householdId, string suffix = "") =>
        $"/api/households/{householdId}/schedule-events{suffix}";

    private static Task<HttpResponseMessage> PostJsonAsync(HttpClient client, string url, string json) =>
        client.PostAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));

    private static Task<HttpResponseMessage> PutJsonAsync(HttpClient client, string url, string json) =>
        client.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));

    private static string Json(
        string title = "Dentist",
        string? memberId = null,
        string start = "2026-12-07T08:00:00",
        string end = "2026-12-07T09:00:00",
        bool isAllDay = false,
        string? repeatDays = null,
        string? repeatUntil = null)
    {
        var memberJson = memberId is null ? "null" : "\"" + memberId + "\"";
        var untilJson = repeatUntil is null ? "null" : "\"" + repeatUntil + "\"";
        var allDayJson = isAllDay ? "true" : "false";

        return $$"""
            {
              "title": "{{title}}",
              "memberId": {{memberJson}},
              "start": "{{start}}",
              "end": "{{end}}",
              "isAllDay": {{allDayJson}},
              "repeatDays": {{repeatDays ?? "[]"}},
              "repeatUntil": {{untilJson}}
            }
            """;
    }

    private async Task<ScheduleEventResponse> CreateAsync(
        HttpClient client,
        Guid householdId,
        string title = "Dentist",
        Guid? memberId = null,
        string start = "2026-12-07T08:00:00",
        string end = "2026-12-07T09:00:00",
        bool isAllDay = false,
        string? repeatDays = null,
        string? repeatUntil = null)
    {
        var response = await PostJsonAsync(
            client,
            Url(householdId),
            Json(title, memberId?.ToString(), start, end, isAllDay, repeatDays, repeatUntil));
        return await ApiClientExtensions.ReadCreatedAsync<ScheduleEventResponse>(response);
    }

    private async Task<PagedResponse<ScheduleOccurrenceResponse>> ListAsync(Guid householdId, string query)
    {
        var response = await _client.GetAsync(Url(householdId, "?" + query));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResponse<ScheduleOccurrenceResponse>>())!;
    }

    [Fact]
    public async Task Create_ReturnsCreatedWithLocation_AndTheCallerAsCreator()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await PostJsonAsync(
            _client,
            Url(household.Id),
            Json(title: "Gym", repeatDays: """["Monday","Wednesday"]""", repeatUntil: "2027-01-31"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<ScheduleEventResponse>())!;
        Assert.Equal(Url(household.Id, $"/{created.Id}"), response.Headers.Location!.AbsolutePath);
        Assert.Equal(household.Id, created.HouseholdId);
        Assert.Equal("Gym", created.Title);
        Assert.Null(created.MemberId);
        Assert.Equal(household.MemberId, created.CreatedByMemberId);
        Assert.Equal(new DateTime(2026, 12, 7, 8, 0, 0), created.Start);
        Assert.Equal(new DateTime(2026, 12, 7, 9, 0, 0), created.End);
        Assert.False(created.IsAllDay);
        Assert.Equal(["Monday", "Wednesday"], created.RepeatDays);
        Assert.Equal(new DateOnly(2027, 1, 31), created.RepeatUntil);
        Assert.Null(created.UpdatedAtUtc);

        var fetched = await _client.GetFromJsonAsync<ScheduleEventResponse>(response.Headers.Location);
        Assert.Equal((created.Id, created.Title, created.Start, created.End), (fetched!.Id, fetched.Title, fetched.Start, fetched.End));
        Assert.Equal(created.RepeatDays, fetched.RepeatDays);
        Assert.Equal(created.RepeatUntil, fetched.RepeatUntil);
        Assert.Equal(created.CreatedByMemberId, fetched.CreatedByMemberId);
    }

    [Fact]
    public async Task Create_AllDayEvent_ForAChild_RoundTrips()
    {
        var household = await _client.CreateHouseholdAsync();
        var member = await _client.CreateMemberAsync(household.Id, "Kid", "Child");

        var created = await CreateAsync(
            _client, household.Id, "Holiday", member.Id, start: "2026-12-06T00:00:00", end: "2026-12-07T00:00:00", isAllDay: true);

        Assert.True(created.IsAllDay);
        Assert.Equal(member.Id, created.MemberId);
        Assert.Empty(created.RepeatDays);
        Assert.Null(created.RepeatUntil);
    }

    [Fact]
    public async Task Create_OmittedRepeatDays_IsAOneOff()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await PostJsonAsync(
            _client,
            Url(household.Id),
            """{ "title": "Once", "start": "2026-12-07T08:00:00", "end": "2026-12-07T09:00:00", "isAllDay": false }""");

        var created = await ApiClientExtensions.ReadCreatedAsync<ScheduleEventResponse>(response);
        Assert.Empty(created.RepeatDays);
    }

    [Fact]
    public async Task Update_ReplacesTheEvent_AndKeepsTheCreator()
    {
        var household = await _client.CreateHouseholdAsync();
        var (member, memberId) = await _factory.JoinAsNewMemberAsync(_client, household.Id);
        var created = await CreateAsync(_client, household.Id, "Old");

        var response = await PutJsonAsync(
            member,
            Url(household.Id, $"/{created.Id}"),
            Json(title: "New", memberId: memberId.ToString(), start: "2026-12-08T10:00:00", end: "2026-12-08T11:00:00"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<ScheduleEventResponse>())!;
        Assert.Equal("New", updated.Title);
        Assert.Equal(memberId, updated.MemberId);
        Assert.Equal(new DateTime(2026, 12, 8, 10, 0, 0), updated.Start);
        Assert.Equal(household.MemberId, updated.CreatedByMemberId);
        Assert.NotNull(updated.UpdatedAtUtc);

        var fetched = await _client.GetFromJsonAsync<ScheduleEventResponse>(Url(household.Id, $"/{created.Id}"));
        Assert.Equal("New", fetched!.Title);
    }

    [Fact]
    public async Task Update_CanTurnARepeatingEventIntoAOneOff()
    {
        var household = await _client.CreateHouseholdAsync();
        var created = await CreateAsync(_client, household.Id, repeatDays: """["Monday"]""", repeatUntil: "2027-01-04");

        var response = await PutJsonAsync(_client, Url(household.Id, $"/{created.Id}"), Json());

        var updated = await ApiClientExtensions.ReadOkAsync<ScheduleEventResponse>(response);
        Assert.Empty(updated.RepeatDays);
        Assert.Null(updated.RepeatUntil);
    }

    [Fact]
    public async Task Delete_ReturnsNoContent_ThenNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var created = await CreateAsync(_client, household.Id);
        var url = Url(household.Id, $"/{created.Id}");

        var deleted = await _client.DeleteAsync(url);
        var again = await _client.DeleteAsync(url);
        var fetched = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, fetched.StatusCode);
        Assert.Equal("ScheduleEvent.NotFound", await again.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task UnknownEvent_IsNotFound_OnEveryRoute()
    {
        var household = await _client.CreateHouseholdAsync();
        var url = Url(household.Id, $"/{Guid.NewGuid()}");

        var get = await _client.GetAsync(url);
        var put = await PutJsonAsync(_client, url, Json());
        var delete = await _client.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal("ScheduleEvent.NotFound", await get.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task EventOfAnotherHousehold_IsNotFound()
    {
        var mine = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var theirs = await CreateAsync(_client, other.Id);
        var url = Url(mine.Id, $"/{theirs.Id}");

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutJsonAsync(_client, url, Json())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(Url(other.Id, $"/{theirs.Id}"))).StatusCode);
    }

    [Fact]
    public async Task AnyMember_CanWriteEventsForThemselves_TheWholeHousehold_AndChildren()
    {
        var household = await _client.CreateHouseholdAsync();
        var (member, memberId) = await _factory.JoinAsNewMemberAsync(_client, household.Id);
        var child = await _client.CreateMemberAsync(household.Id, "Kid", "Child");

        var own = await CreateAsync(member, household.Id, "Own", memberId);
        var forAll = await CreateAsync(member, household.Id, "For all");
        var forChild = await CreateAsync(member, household.Id, "Football", child.Id);
        Assert.Equal(memberId, forChild.CreatedByMemberId);

        // Events for everyone and for children are anyone's to edit and delete.
        var edit = await PutJsonAsync(_client, Url(household.Id, $"/{forChild.Id}"), Json(title: "Swimming", memberId: child.Id.ToString()));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(Url(household.Id, $"/{forAll.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await member.DeleteAsync(Url(household.Id, $"/{own.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Member_CannotWriteAnotherAdultsEvents()
    {
        var household = await _client.CreateHouseholdAsync();
        var (member, memberId) = await _factory.JoinAsNewMemberAsync(_client, household.Id);
        var ownersEvent = await CreateAsync(_client, household.Id, "Owner's", household.MemberId);
        var membersEvent = await CreateAsync(member, household.Id, "Member's", memberId);

        var create = await PostJsonAsync(member, Url(household.Id), Json(memberId: household.MemberId.ToString()));
        var takeOver = await PutJsonAsync(member, Url(household.Id, $"/{ownersEvent.Id}"), Json(title: "Mine", memberId: memberId.ToString()));
        var handOver = await PutJsonAsync(member, Url(household.Id, $"/{membersEvent.Id}"), Json(memberId: household.MemberId.ToString()));
        var delete = await member.DeleteAsync(Url(household.Id, $"/{ownersEvent.Id}"));
        var ownerDeletes = await _client.DeleteAsync(Url(household.Id, $"/{membersEvent.Id}"));

        foreach (var response in new[] { create, takeOver, handOver, delete, ownerDeletes })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("ScheduleEvent.NotYourEvent", await response.ReadErrorCodeAsync());
        }

        var unchanged = await _client.GetFromJsonAsync<ScheduleEventResponse>(Url(household.Id, $"/{ownersEvent.Id}"));
        Assert.Equal("Owner's", unchanged!.Title);
    }

    [Fact]
    public async Task NonMember_GetsNotFound_OnEveryRoute()
    {
        var household = await _client.CreateHouseholdAsync();
        var created = await CreateAsync(_client, household.Id);
        var stranger = _factory.CreateClientFor(TestUser.Friend);

        var list = await stranger.GetAsync(Url(household.Id, "?from=2026-12-01&to=2026-12-31"));
        var get = await stranger.GetAsync(Url(household.Id, $"/{created.Id}"));
        var post = await PostJsonAsync(stranger, Url(household.Id), Json());
        var put = await PutJsonAsync(stranger, Url(household.Id, $"/{created.Id}"), Json());
        var delete = await stranger.DeleteAsync(Url(household.Id, $"/{created.Id}"));

        Assert.All(
            new[] { list, get, post, put, delete },
            response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(Url(household.Id, $"/{created.Id}"))).StatusCode);
    }

    public static TheoryData<string, string> InvalidBodies() => new()
    {
        { "end equals start", Json(start: "2026-12-07T08:00:00", end: "2026-12-07T08:00:00") },
        { "end before start", Json(start: "2026-12-07T08:00:00", end: "2026-12-07T07:00:00") },
        { "all-day start not at midnight", Json(start: "2026-12-07T08:00:00", end: "2026-12-08T00:00:00", isAllDay: true) },
        { "all-day end not at midnight", Json(start: "2026-12-07T00:00:00", end: "2026-12-07T23:59:00", isAllDay: true) },
        { "start before 2000", Json(start: "1999-12-31T08:00:00", end: "1999-12-31T09:00:00") },
        { "end after 2100", Json(start: "2100-12-31T08:00:00", end: "2101-01-01T08:00:00") },
        { "repeatUntil after 2100", Json(repeatDays: """["Monday"]""", repeatUntil: "2101-01-01") },
        { "repeating longer than 24 hours", Json(end: "2026-12-08T09:00:01", repeatDays: """["Monday"]""") },
        { "repeatDays without start weekday", Json(repeatDays: """["Tuesday"]""") },
        { "duplicate repeatDays", Json(repeatDays: """["Monday","Monday"]""") },
        { "unknown repeatDays value", Json(repeatDays: """["Monday","Funday"]""") },
        { "numeric repeatDays value", Json(repeatDays: """["1"]""") },
        { "repeatUntil without repeatDays", Json(repeatUntil: "2027-01-01") },
        { "repeatUntil before start date", Json(repeatDays: """["Monday"]""", repeatUntil: "2026-12-06") },
        { "start with Z", Json(start: "2026-12-07T08:00:00Z") },
        { "end with Z", Json(end: "2026-12-07T09:00:00Z") },
        { "start with offset", Json(start: "2026-12-07T08:00:00+01:00") },
        { "end with offset", Json(end: "2026-12-07T09:00:00-05:00") },
        { "empty title", Json(title: "") },
        { "title over 200 characters", Json(title: new string('x', 201)) },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Create_WithInvalidBody_ReturnsBadRequest(string reason, string json)
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await PostJsonAsync(_client, Url(household.Id), json);

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{reason}: expected 400 but got {(int)response.StatusCode}");
    }

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Update_WithInvalidBody_ReturnsBadRequest_AndChangesNothing(string reason, string json)
    {
        var household = await _client.CreateHouseholdAsync();
        var created = await CreateAsync(_client, household.Id, "Original");

        var response = await PutJsonAsync(_client, Url(household.Id, $"/{created.Id}"), json);

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{reason}: expected 400 but got {(int)response.StatusCode}");
        var fetched = await _client.GetFromJsonAsync<ScheduleEventResponse>(Url(household.Id, $"/{created.Id}"));
        Assert.Equal("Original", fetched!.Title);
    }

    [Fact]
    public async Task Create_ForAMemberOfAnotherHousehold_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var foreign = await _client.CreateMemberAsync(other.Id, "Stranger");

        var create = await PostJsonAsync(_client, Url(household.Id), Json(memberId: foreign.Id.ToString()));
        var unknown = await PostJsonAsync(_client, Url(household.Id), Json(memberId: Guid.NewGuid().ToString()));
        var existing = await CreateAsync(_client, household.Id);
        var update = await PutJsonAsync(_client, Url(household.Id, $"/{existing.Id}"), Json(memberId: foreign.Id.ToString()));

        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
    }

    [Fact]
    public async Task Create_ExactlyOneDayRepeating_IsAllowed()
    {
        var household = await _client.CreateHouseholdAsync();

        var created = await CreateAsync(
            _client, household.Id, start: "2026-12-07T00:00:00", end: "2026-12-08T00:00:00", isAllDay: true, repeatDays: """["Monday"]""");

        Assert.Equal(["Monday"], created.RepeatDays);
    }

    [Theory]
    [InlineData("")]
    [InlineData("from=2026-12-01")]
    [InlineData("to=2026-12-31")]
    [InlineData("from=2026-12-02&to=2026-12-01")]
    [InlineData("from=2026-12-01&to=2027-02-01")]
    [InlineData("from=not-a-date&to=2026-12-31")]
    [InlineData("from=2026-12-01&to=2026-12-31&memberId=not-a-guid")]
    public async Task List_WithAnInvalidRange_ReturnsBadRequest(string query)
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.GetAsync(Url(household.Id, "?" + query));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_SpanOf62Days_IsAllowed()
    {
        var household = await _client.CreateHouseholdAsync();

        var page = await ListAsync(household.Id, "from=2026-12-01&to=2027-01-31");

        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task List_ReturnsOneOffsOnceAndOnlyWhenTheyOverlapTheRange()
    {
        var household = await _client.CreateHouseholdAsync();
        var inside = await CreateAsync(_client, household.Id, "Inside", start: "2026-12-10T14:00:00", end: "2026-12-10T15:00:00");
        var crossingFrom = await CreateAsync(_client, household.Id, "Crossing from", start: "2026-11-30T20:00:00", end: "2026-12-01T01:00:00");
        var crossingTo = await CreateAsync(_client, household.Id, "Crossing to", start: "2026-12-31T23:00:00", end: "2027-01-01T02:00:00");
        await CreateAsync(_client, household.Id, "Ends at from", start: "2026-11-30T20:00:00", end: "2026-12-01T00:00:00");
        await CreateAsync(_client, household.Id, "Starts after to", start: "2027-01-01T00:00:00", end: "2027-01-01T01:00:00");
        await CreateAsync(_client, household.Id, "Way before", start: "2026-10-01T00:00:00", end: "2026-10-01T01:00:00");

        var page = await ListAsync(household.Id, "from=2026-12-01&to=2026-12-31");

        Assert.Equal(
            [crossingFrom.Id, inside.Id, crossingTo.Id],
            page.Items.Select(i => i.ScheduleEventId));
        Assert.All(page.Items, i => Assert.False(i.IsRecurring));
        var first = page.Items[0];
        Assert.Equal((crossingFrom.Title, crossingFrom.Start, crossingFrom.End), (first.Title, first.Start, first.End));
    }

    [Fact]
    public async Task List_ExpandsWeeklyEvents_UntilRepeatUntilInclusive()
    {
        var household = await _client.CreateHouseholdAsync();
        var gym = await CreateAsync(
            _client, household.Id, "Gym", repeatDays: """["Monday","Wednesday"]""", repeatUntil: "2026-12-16");

        var page = await ListAsync(household.Id, "from=2026-12-01&to=2027-01-31");

        Assert.Equal(
            [
                new DateTime(2026, 12, 7, 8, 0, 0),
                new DateTime(2026, 12, 9, 8, 0, 0),
                new DateTime(2026, 12, 14, 8, 0, 0),
                new DateTime(2026, 12, 16, 8, 0, 0),
            ],
            page.Items.Select(i => i.Start));
        Assert.All(page.Items, i => Assert.Equal(TimeSpan.FromHours(1), i.End - i.Start));
        Assert.All(page.Items, i => Assert.True(i.IsRecurring));
        Assert.All(page.Items, i => Assert.Equal(gym.Id, i.ScheduleEventId));
        Assert.Equal(4, page.TotalCount);
    }

    [Fact]
    public async Task List_IncludesAnOccurrenceThatStartedBeforeFrom()
    {
        var household = await _client.CreateHouseholdAsync();
        await CreateAsync(
            _client, household.Id, "Night shift",
            start: "2026-12-06T22:00:00", end: "2026-12-07T02:00:00", repeatDays: """["Sunday"]""");

        var page = await ListAsync(household.Id, "from=2026-12-14&to=2026-12-14");

        var occurrence = Assert.Single(page.Items);
        Assert.Equal(new DateTime(2026, 12, 13, 22, 0, 0), occurrence.Start);
        Assert.Equal(new DateTime(2026, 12, 14, 2, 0, 0), occurrence.End);
    }

    [Fact]
    public async Task List_WeeklyEvent_KeepsItsWallClockTimeAcrossDaylightSavingChanges()
    {
        var household = await _client.CreateHouseholdAsync();
        await CreateAsync(
            _client, household.Id, "Sunday brunch",
            start: "2027-03-07T08:00:00", end: "2027-03-07T09:00:00", repeatDays: """["Sunday"]""");

        var page = await ListAsync(household.Id, "from=2027-03-01&to=2027-04-05");

        Assert.Equal(5, page.TotalCount);
        Assert.All(page.Items, i => Assert.Equal(new TimeSpan(8, 0, 0), i.Start.TimeOfDay));
    }

    [Fact]
    public async Task List_AllDayEvent_AppearsOnlyOnItsDay()
    {
        var household = await _client.CreateHouseholdAsync();
        await CreateAsync(_client, household.Id, "Holiday", start: "2026-12-06T00:00:00", end: "2026-12-07T00:00:00", isAllDay: true);

        var onTheDay = await ListAsync(household.Id, "from=2026-12-06&to=2026-12-06");
        var nextDay = await ListAsync(household.Id, "from=2026-12-07&to=2026-12-07");

        Assert.True(Assert.Single(onTheDay.Items).IsAllDay);
        Assert.Empty(nextDay.Items);
    }

    [Fact]
    public async Task List_OrdersByStartEndTitleAndId_AndPagesTheOccurrences()
    {
        var household = await _client.CreateHouseholdAsync();
        await CreateAsync(_client, household.Id, "C late", start: "2026-12-07T12:00:00", end: "2026-12-07T13:00:00");
        await CreateAsync(_client, household.Id, "B long", start: "2026-12-07T08:00:00", end: "2026-12-07T10:00:00");
        await CreateAsync(_client, household.Id, "B short", start: "2026-12-07T08:00:00", end: "2026-12-07T09:00:00");
        await CreateAsync(_client, household.Id, "A short", start: "2026-12-07T08:00:00", end: "2026-12-07T09:00:00");

        var all = await ListAsync(household.Id, "from=2026-12-07&to=2026-12-07");
        var first = await ListAsync(household.Id, "from=2026-12-07&to=2026-12-07&page=1&pageSize=3");
        var second = await ListAsync(household.Id, "from=2026-12-07&to=2026-12-07&page=2&pageSize=3");

        Assert.Equal(["A short", "B short", "B long", "C late"], all.Items.Select(i => i.Title));
        Assert.Equal(["A short", "B short", "B long"], first.Items.Select(i => i.Title));
        Assert.Equal(["C late"], second.Items.Select(i => i.Title));
        Assert.Equal((4, 3, 2), (second.TotalCount, second.PageSize, second.Page));
        Assert.Equal(4, first.TotalCount);
        Assert.Equal(2, first.TotalPages);
    }

    [Fact]
    public async Task List_PagesAcrossExpandedOccurrences_AndCapsThePageSize()
    {
        var household = await _client.CreateHouseholdAsync();
        await CreateAsync(_client, household.Id, "Weekly", repeatDays: """["Monday"]"""); // 8 Mondays from 7 Dec
        await CreateAsync(
            _client, household.Id, "Daily", start: "2026-12-07T10:00:00", end: "2026-12-07T11:00:00",
            repeatDays: """["Monday","Tuesday","Wednesday","Thursday","Friday","Saturday","Sunday"]"""); // 56 days from 7 Dec

        var all = await ListAsync(household.Id, "from=2026-12-01&to=2027-01-31&pageSize=1000");
        var secondPage = await ListAsync(household.Id, "from=2026-12-01&to=2027-01-31&pageSize=10&page=2");
        var lastPage = await ListAsync(household.Id, "from=2026-12-01&to=2027-01-31&pageSize=30&page=3");

        Assert.Equal(100, all.PageSize);
        Assert.Equal(64, all.TotalCount);
        Assert.Equal(64, all.Items.Count);
        Assert.Equal(all.Items.Skip(10).Take(10).Select(i => i.Start), secondPage.Items.Select(i => i.Start));
        Assert.Equal(64, secondPage.TotalCount);
        Assert.Equal(4, lastPage.Items.Count);
        Assert.Equal(3, lastPage.TotalPages);
    }

    [Fact]
    public async Task List_FiltersByMember_AndAlwaysIncludesHouseholdWideEvents()
    {
        var household = await _client.CreateHouseholdAsync();
        var anna = await _client.CreateMemberAsync(household.Id, "Anna", "Child");
        var ben = await _client.CreateMemberAsync(household.Id, "Ben", "Child");
        var carl = await _client.CreateMemberAsync(household.Id, "Carl", "Child");
        await CreateAsync(_client, household.Id, "Anna's", anna.Id, start: "2026-12-07T08:00:00", end: "2026-12-07T09:00:00");
        await CreateAsync(_client, household.Id, "Ben's", ben.Id, start: "2026-12-07T09:00:00", end: "2026-12-07T10:00:00");
        await CreateAsync(_client, household.Id, "Carl's", carl.Id, start: "2026-12-07T10:00:00", end: "2026-12-07T11:00:00");
        await CreateAsync(_client, household.Id, "Everyone's", null, start: "2026-12-07T11:00:00", end: "2026-12-07T12:00:00");
        var range = "from=2026-12-07&to=2026-12-07";

        var everything = await ListAsync(household.Id, range);
        var onlyAnna = await ListAsync(household.Id, $"{range}&memberId={anna.Id}");
        var annaAndBen = await ListAsync(household.Id, $"{range}&memberId={anna.Id}&memberId={ben.Id}");

        Assert.Equal(["Anna's", "Ben's", "Carl's", "Everyone's"], everything.Items.Select(i => i.Title));
        Assert.Equal(["Anna's", "Everyone's"], onlyAnna.Items.Select(i => i.Title));
        Assert.Equal(["Anna's", "Ben's", "Everyone's"], annaAndBen.Items.Select(i => i.Title));
        Assert.Equal(3, annaAndBen.TotalCount);
        Assert.Equal(anna.Id, onlyAnna.Items[0].MemberId);
        Assert.Null(onlyAnna.Items[1].MemberId);
    }

    [Fact]
    public async Task List_NeverReturnsEventsOfOtherHouseholds()
    {
        var mine = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        await CreateAsync(_client, mine.Id, "Mine");
        await CreateAsync(_client, other.Id, "Theirs");

        var page = await ListAsync(mine.Id, "from=2026-12-01&to=2026-12-31");

        Assert.Equal(["Mine"], page.Items.Select(i => i.Title));
    }

    [Fact]
    public async Task DeleteMember_DeletesTheirEvents_AndKeepsOnesTheyCreated_WithoutAConflict()
    {
        var household = await _client.CreateHouseholdAsync();
        var (member, memberId) = await _factory.JoinAsNewMemberAsync(_client, household.Id);
        var child = await _client.CreateMemberAsync(household.Id, "Kid", "Child");
        var forMember = await CreateAsync(member, household.Id, "For member", memberId);
        var createdByMemberForChild = await CreateAsync(member, household.Id, "By member for child", child.Id);
        var createdByMemberForAll = await CreateAsync(member, household.Id, "By member for all");
        Assert.Equal(memberId, createdByMemberForAll.CreatedByMemberId);

        var response = await _client.DeleteAsync($"/api/households/{household.Id}/members/{memberId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(Url(household.Id, $"/{forMember.Id}"))).StatusCode);
        var keptForChild = await _client.GetFromJsonAsync<ScheduleEventResponse>(Url(household.Id, $"/{createdByMemberForChild.Id}"));
        var keptForAll = await _client.GetFromJsonAsync<ScheduleEventResponse>(Url(household.Id, $"/{createdByMemberForAll.Id}"));
        Assert.Null(keptForChild!.CreatedByMemberId);
        Assert.Equal(child.Id, keptForChild.MemberId);
        Assert.Null(keptForAll!.CreatedByMemberId);
    }

    [Fact]
    public async Task Events_AreStoredAsWallClockTimes()
    {
        var household = await _client.CreateHouseholdAsync();
        var created = await CreateAsync(_client, household.Id, start: "2026-03-28T02:30:00", end: "2026-03-28T03:30:00");

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await dbContext.ScheduleEvents.AsNoTracking().SingleAsync(e => e.Id == created.Id);

        Assert.Equal(new DateTime(2026, 3, 28, 2, 30, 0), stored.Start);
        Assert.Equal(DateTimeKind.Unspecified, stored.Start.Kind);
    }

    [Fact]
    public async Task DeleteHousehold_DeletesItsEvents()
    {
        var household = await _client.CreateHouseholdAsync();
        var member = await _client.CreateMemberAsync(household.Id, "Kid", "Child");
        await CreateAsync(_client, household.Id, "One");
        await CreateAsync(_client, household.Id, "Two", member.Id, repeatDays: """["Monday"]""");

        var response = await _client.DeleteAsync($"/api/households/{household.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await dbContext.ScheduleEvents.AnyAsync(e => e.HouseholdId == household.Id));
    }
}
