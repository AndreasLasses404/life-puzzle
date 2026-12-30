# LifePuzzle API

Life Puzzle (Swedish: *Livspusslet*) is a household organizer for families who share costs. This repository is its backend: a REST API written in C# on .NET 10 (ASP.NET Core minimal APIs, EF Core, PostgreSQL), following Clean Architecture.

What a household can do with it:

- **Shared budget.** Members record each month's incomes, expenses and food budget; the API calculates the transfers that leave every participant with the same amount after all expenses and their food-account share are paid.
- **Grocery lists** with categories and drag-and-drop ordering, pushed live to every member over SignalR.
- **Pantry** tracking (fridge, freezer, cupboard) with low-stock and best-before alerts, linked to the grocery lists.
- **Schedule** of one-off and weekly recurring events.

Sign-in is Google through Firebase Authentication; the API only validates the tokens. The web frontend is a separate React app in [life-puzzle-fe](https://github.com/AndreasLasses404/life-puzzle-fe).

**Quick start:** see [Running with Docker](#running-with-docker) (needs only Docker and a Firebase project) or [Running locally](#running-locally). The [Deploying to Google Cloud](#deploying-to-google-cloud) section describes the hosted setup and is optional.

## Projects

- **LifePuzzle.Domain** — entities and business invariants. No dependencies.
- **LifePuzzle.Contracts** — request/response DTOs (DataAnnotations-validated). No dependencies.
- **LifePuzzle.Application** — all business logic, as one query (reads) or service (writes) class per endpoint, organized into top-level `Queries/`, `Services/`, and `Repositories/` folders (one subfolder per feature under `Queries`/`Services`). Depends on Domain + Contracts; `Repositories/` holds the interfaces Infrastructure implements (Dependency Inversion).
- **LifePuzzle.Infrastructure** — EF Core + PostgreSQL repository implementations, DbContext, migrations.
- **LifePuzzle.Api** — minimal API endpoints (one class per endpoint, auto-registered via `IEndpoint`), Swagger, validation, DI wiring, `Program.cs`.
- **LifePuzzle.UnitTests** — xUnit + Moq tests for Domain and Application logic.
- **LifePuzzle.IntegrationTests** — xUnit + `WebApplicationFactory` + Testcontainers (real PostgreSQL) tests through the HTTP layer.

## Architecture conventions

- **Dependency rule**: `Api → Application/Infrastructure/Contracts → Domain`. Domain and Contracts have no outward dependencies.
- **Query/Service per endpoint**: each endpoint has exactly one `IQuery<TRequest,TResponse>` (GET) or `IService<TRequest,TResponse>` (POST/PUT/DELETE) implementation in Application. All business rules live there.
- **Repositories own all database access.** Application depends only on repository interfaces (e.g. `IMonthRepository`); Infrastructure implements them with EF Core.
- **Result pattern**: Application methods return `Result<T>` instead of throwing for expected failures (not found, validation, conflict). The Api layer maps `Result` failures to `ProblemDetails` via `ResultExtensions.ToProblem()`.
- **Minimal API validation**: request DTOs use `System.ComponentModel.DataAnnotations`; `builder.Services.AddValidation()` (built into ASP.NET Core 10) validates them automatically and returns 400 on failure — no manual validation code in endpoints.

## Domain

- **Households** are the isolation unit; everything lives under `/api/households/{householdId}` and only the household's members can reach it.
- **Members** belong to a household. A member is linked to a Google account once that person signs in (via an invitation); a member can also stay unlinked (e.g. a child). Each household has exactly one **owner** — its creator.
- A member has a **kind**, `Adult` (default) or `Child`, set by the owner when adding or editing the member. It is separate from the role: children have the same access as other members, and the owner must stay an `Adult` (`409` `Member.IsOwner` otherwise). Children are left out of a new month's default participants (`POST …/months` without `participantIds`); they can still be added explicitly, and `POST …/months/next` copies the previous month's participants whatever their kind. A person who joins through an invitation without a chosen member is an `Adult`; linking to an existing `Child` member keeps it a `Child`.
- A household has a **currency**: a three-letter uppercase ISO 4217 code (`^[A-Z]{3}$`, format-checked only), `SEK` by default. It is a display code for the client: the API stores no symbol and never converts amounts, so changing it leaves every stored amount as it is.
- **Months** (one per year/month per household) hold a food budget and their own list of participants, so later membership changes don't rewrite past months.
- A month has a **status**: `New` (just created, nothing edited), `Open` (edited, in progress) or `Settled` (locked). Every new month starts `New`; the first successful edit of the month or its incomes/expenses makes it `Open`. Any member can settle a month or reopen it (`PUT …/status`). While a month is `Settled`, changing or deleting the month or its incomes/expenses returns `409` (`Month.Settled`) until it is reopened; reading it, including its settlement, works as usual. Months that existed before statuses were introduced are `Open`.
- The next month is created by copying the household's latest month (`POST …/months/next`): food budget, participants, incomes and expenses are copied, and the copy remembers its source in `copiedFromMonthId`.
- **Incomes** and **expenses** are individual entries per participant within a month. Members write only their own entries; the owner can also write the entries of members nobody is linked to (e.g. a child), but not those of other linked members (`403`, `Entry.NotYourEntry`).
- **Grocery lists** belong to a household; any member can create lists and add, edit, tick off or remove items. Each list owns an ordered set of free-text **categories** (up to 50 per list, names trimmed, 1–50 characters, unique within the list ignoring case, possibly empty; new lists start with none) that members can add, remove while no item uses them, and reorder; the list detail returns them in order, including empty ones. An item names its category as free text (`category`, at most 50 characters; null or blank means uncategorized): a name matching an existing category ignoring case links to it, an unknown name creates a new category at the end of the order (`409` `GroceryCategory.Full` when the list already has 50). The server does not filter items by category. A category can be renamed (its position stays; a name another category already has is rejected, nothing is merged). Each item also has a zero-based `position` within its category on the list (items without a category form their own group): new items go to the end of their group, changing an item's category via `PUT` moves it to the end of the new category, and `PUT …/items/{groceryItemId}/position` moves an item to any category of the list and position. Items are returned ordered by `position`, then oldest first, so clients group by category and keep that order; gaps in positions are allowed (deleting or putting away items does not renumber), only a move renumbers. A copied list keeps the source's positions. A list can record which member is out shopping (`shopperMemberId`, one optional member per list; it is cleared when that member is deleted and by a successful put-away). A list is `Active` or `Done` (`status`): any member can mark it done (`PUT .../status`), which records when (`completedAtUtc`) and by which member (`completedByMemberId`, cleared if that member is deleted) it was completed and clears the shopper, and can reopen it again. Put-away never changes the status. While a list is done, creating, updating or deleting items, the low-stock import, put-away and setting the shopper are rejected with 409 `GroceryList.Done`; reading, renaming and deleting the list still work. Changes are pushed live to the other members (see [Realtime updates](#realtime-updates)).
- **Pantry** items record what the household has at home: quantity (up to three decimals) with an optional unit, storage place (`storagePlace`: `Fridge`, `Freezer` or `Cupboard`), best-before date, an optional `frozenOn` date (only allowed for `Freezer` items, otherwise `400`) and low-stock threshold. An item is `isLowStock` once its quantity is at or below the threshold. An item is `isExpiringSoon` when its best-before date is set and on or before today + 3 days (already expired items included); `daysUntilExpiry` is the best-before date minus today in days (0 today, 1 tomorrow, negative when past, `null` without a date). "Today" is the UTC date; there is no household time zone, and the 3-day window is fixed. Items that are low on stock or expiring soon "need attention" (`needsAttention=true` list filter). Counting up or down goes through adjustments, which are safe when two members do it at once.
- **Pantry ↔ grocery lists**: a grocery item can link to the pantry item it restocks (`pantryItemId`) with how much to add in the pantry item's unit (`pantryQuantity`, default 1). A low-stock import fills a list from the pantry; a put-away restocks the pantry from the ticked items and clears them, all in one transaction. Ticking alone never changes the pantry. `PUT` on a grocery item replaces the link too: send the link fields back to keep it. Deleting a pantry item unlinks its grocery items.
- **Schedule events** are calendar entries of a household, for one member (`memberId`) or for everyone (`memberId: null`), timed or all-day, optionally repeating weekly. Times are **wall-clock local date-times without an offset** (`2026-12-07T08:00:00`): no time zone is stored and nothing is converted to UTC, so a weekly 08:00 event stays at 08:00 across a daylight-saving change; a time with an offset or `Z` is `400`. An all-day event starts and ends at 00:00 with an exclusive end (6 Dec is `2026-12-06T00:00` → `2026-12-07T00:00`). **Weekly repeats** are a set of weekday names (`repeatDays`) plus an optional inclusive `repeatUntil`: the event occurs on every date from its start whose weekday is in the set, at the same time of day and duration (so the start's weekday must be in the set and an occurrence lasts at most 24 hours). There are no per-occurrence exceptions; editing or deleting an event applies to the whole series. `GET …/schedule-events?from&to` returns every occurrence overlapping the days `from`..`to` (at most 62 days), ordered by start, end, title and id, optionally filtered with repeated `memberId` values (household-wide events are always included). Deleting a member deletes the events for them; events they created stay, with `createdByMemberId` cleared.
- **Settlement** (computed on every read, never stored): each participant pays `foodBudget / participants` into the joint food account; `leftOver = incomes − expenses − foodShare`; transfers bring every participant to the average left-over amount (greedy, at most `n − 1` transfers, rounded to cents).



## Endpoints

All collection `GET`s are paginated (`page`, `pageSize`). Errors are RFC 9457 Problem Details. Swagger UI documents the full contract.

| Method & path | Purpose |
|---|---|
| `GET/POST /api/households` | list / create household (`name`, optional `currency`, default `SEK`) |
| `GET/PUT/DELETE /api/households/{householdId}` | read / update (`name`, optional `currency` — omitted keeps the current one) / delete (cascades everything). A `currency` that isn't three uppercase letters is `400` |
| `GET /api/households` | only households the caller is a member of, with the caller's `role` and own `memberId` (every household response carries both) |
| `GET/POST /api/households/{householdId}/members` | list / add member (`name`, optional `kind`: `Adult` (default) or `Child`, otherwise `400`); members carry `kind` |
| `GET/PUT/DELETE /api/households/{householdId}/members/{memberId}` | read / update (`name`, optional `kind` — omitted keeps the current one; `Child` for the owner is `409` `Member.IsOwner`) / remove (409 if the member is in a month, or is the owner) |
| `DELETE /api/households/{householdId}/members/{memberId}/user-link` | remove that person's access; the member and their history stay |
| `GET/POST /api/households/{householdId}/months` | list (newest first; each month includes its `settlement`) / create (`year`, `month`, `foodBudget`, optional `participantIds` — defaults to the household's `Adult` members; children can be listed explicitly) |
| `POST /api/households/{householdId}/months/next` | no body; create the calendar month after the latest month as a copy of it (food budget, participants, incomes, expenses): `201` with status `New` and `copiedFromMonthId`; `409` (`Month.NoPreviousMonth`) when the household has no months, `400` past 2100-12 |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}` | detail with `status`, `settledAtUtc`, `copiedFromMonthId`, incomes, expenses and settlement / replace `foodBudget` + `participantIds` / delete (`PUT` and `DELETE` return `409` `Month.Settled` while the month is Settled) |
| `PUT /api/households/{householdId}/months/{monthId}/status` | `{ "status": "Settled" }` marks the month's transfers as done and locks it (`settledAtUtc` is set); `{ "status": "Open" }` reopens it. Any other status, including `New`, is `400` |
| `GET /api/households/{householdId}/months/{monthId}/settlement` | settlement only |
| `GET/POST /api/households/{householdId}/months/{monthId}/incomes` | list / add income (own entries; the owner also for unlinked members; `409` `Month.Settled` while Settled) |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}/incomes/{incomeId}` | read / replace / delete income (same rules) |
| `GET/POST /api/households/{householdId}/months/{monthId}/expenses` | list / add expense (same rules) |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}/expenses/{expenseId}` | read / replace / delete expense (same rules) |
| `GET/POST /api/households/{householdId}/grocery-lists` | list (newest first; each with `shopperMemberId`, `status`, `completedAtUtc`, `completedByMemberId`, `itemCount` and `checkedItemCount` (also on every other list response and on `GroceryListCreated`/`GroceryListUpdated`, which are not sent when only items change); optional `status=Active` or `status=Done` returns only lists with that status, with `totalCount` matching the filter; any other value is 400) / create (`name`; new lists are `Active`, copies too; optional `copyFromListId`: a list of the same household to copy; the copy gets its own copy of every source category (same names and order, empty ones included) and every item is copied with its name, category, quantity and pantry link (`pantryItemId`, `pantryQuantity`), unticked and in the same order, while the shopper is not copied and the source is unchanged; 400 `GroceryList.CopySourceNotFound` if the source does not exist or belongs to another household, and nothing is created) |
| `GET/PUT/DELETE /api/households/{householdId}/grocery-lists/{groceryListId}` | detail with all items (by `position`, then oldest first, at most 500) and categories, `shopperMemberId` and the status fields / rename (`name` only; leaves the shopper and status unchanged, also allowed on a done list) / delete (with its items; also allowed on a done list) |
| `PUT /api/households/{householdId}/grocery-lists/{groceryListId}/shopper` | set who is shopping: `{ "memberId": <guid or null> }`, null clears it; any member may call it; returns the updated list. 400 if `memberId` is not a member of this household; 409 `GroceryList.Done` on a done list |
| `PUT /api/households/{householdId}/grocery-lists/{groceryListId}/status` | set the list's status: `{ "status": "Active" \| "Done" }`; any member may call it; returns the updated list. `Done` records `completedAtUtc` (now) and `completedByMemberId` (the calling member) and clears the shopper; `Active` reopens the list and clears both completion fields (the shopper stays empty). Setting the status the list already has is a 200 no-op that keeps the original completion and sends no realtime event. 400 for a missing or unknown status |
| `GET/POST /api/households/{householdId}/grocery-lists/{groceryListId}/items` | list / add item (`name`, optional `quantity` such as "500 g", optional free-text `category`, created on the list if new; `409` when that would be the 51st category; 409 `GroceryList.Done` on a done list) |
| `GET/PUT/DELETE /api/households/{householdId}/grocery-lists/{groceryListId}/items/{groceryItemId}` | read / replace (`name`, `quantity`, `isChecked`, `category`, `pantryItemId`, `pantryQuantity`; an omitted `category` clears it; every item response carries its `position`) / delete item |
| `PUT /api/households/{householdId}/grocery-lists/{groceryListId}/items/{groceryItemId}/position` | move an item: `{ "categoryId": <guid of one of the list's categories, or null for uncategorised>, "position": <int >= 0> }` (a `position` past the end puts the item last). The target category and, if it changed, the source category are renumbered 0..n-1 and the other items keep their relative order. Returns 200 `{ householdId, groceryListId, items }` with the full items of the target and source categories in their new order. 400 for a negative position, 404 for an unknown list, an item not on it or a `categoryId` that is not one of the list's categories, 409 `GroceryCategory.Conflict` if the target category is deleted at the same moment; 409 `GroceryList.Done` on a done list; last write wins |
| `POST /api/households/{householdId}/grocery-lists/{groceryListId}/categories` | `{ "name": "Dairy" }` adds a category at the end of the order: `201` with `{ id, groceryListId, name, position }`; `400` for an empty or over-long name, `409` when the name exists on the list (ignoring case) or the list already has 50 categories |
| `GET/PUT/DELETE /api/households/{householdId}/grocery-lists/{groceryListId}/categories/{categoryId}` | read / rename (`{ "name": "Dairy" }`, same name rules as adding: `200` with `{ id, groceryListId, name, position }`, the position is unchanged; `400` `GroceryCategory.InvalidName` for an empty or over-long name, `404` for an unknown list or category, `409` `GroceryCategory.AlreadyExists` when another category of the list has that name ignoring case; a different capitalisation of its own name is allowed, renaming to its current name is a `200` no-op that sends nothing, and it also works on a done list; items follow the new name automatically) / delete a category: `204`, or `409` while any item still uses it (also when an item is added at the same moment) |
| `PUT /api/households/{householdId}/grocery-lists/{groceryListId}/categories/order` | `{ "categoryIds": [...] }` stores that order and returns the full ordered list; `409` unless the ids are exactly the list's current categories, each once |
| `POST /api/households/{householdId}/grocery-lists/{groceryListId}/low-stock-imports` | add every low-stock pantry item not yet linked on the list (linked, `pantryQuantity` 1); returns the added items |
| `POST /api/households/{householdId}/grocery-lists/{groceryListId}/put-aways` | "we're home": linked ticked items restock the pantry, all ticked items leave the list; returns restocked pantry items and removed item ids. A successful put-away (even with nothing ticked) also clears the list's shopper. 409 if something changed at the same time (nothing is applied, the shopper stays) |
| `GET/POST /api/households/{householdId}/pantry-items` | list by name / add (`name`, `quantity`, optional `unit`, `storagePlace`, `frozenOn`, `bestBefore`, `lowStockThreshold`). List filters, combined with AND: `lowStock=true` (running low), `expiringSoon=true` (best-before within 3 days of today's UTC date, expired included), `needsAttention=true` (low stock or expiring soon, each item once; expiring first by best-before date, then low stock by name; `totalCount` is the alert count), `storagePlace=Fridge\|Freezer\|Cupboard` (`400` for other values). Items carry `storagePlace`, `frozenOn`, `isExpiringSoon` and `daysUntilExpiry` |
| `GET/PUT/DELETE /api/households/{householdId}/pantry-items/{pantryItemId}` | read / replace / delete |
| `POST /api/households/{householdId}/pantry-items/{pantryItemId}/adjustments` | add (`delta` > 0) or take (`delta` < 0); never below 0; returns the updated item. 409 if someone else changed the item at the same moment: reload and retry |
| `GET /api/households/{householdId}/schedule-events?from=2026-12-01&to=2026-12-31` | occurrences overlapping the days `from`..`to` inclusive (both required, at most 62 days; `400` otherwise), recurring events already expanded: `scheduleEventId`, `title`, `memberId`, `isAllDay`, `start`, `end`, `isRecurring`. Optional repeated `memberId=…` keeps only those members' events plus household-wide ones. Ordered by start, end, title, id; paged (`page`, `pageSize`) |
| `POST /api/households/{householdId}/schedule-events` | create (`201` + `Location`): `title` (≤ 200), `memberId` (or `null` for the whole household), `start`, `end` (local date-times without offset), `isAllDay`, `repeatDays` (e.g. `["Monday","Wednesday"]`, optional), `repeatUntil` (optional). `400` when `end` ≤ `start`, the member isn't in the household, an all-day time isn't 00:00, a year is outside 2000–2100, or the repeat rules are broken (longer than 24 h, start's weekday missing, duplicate/unknown weekday, `repeatUntil` without `repeatDays` or before the start) |
| `GET/PUT/DELETE /api/households/{householdId}/schedule-events/{scheduleEventId}` | read / replace (same body and rules) / delete the whole event or series (`404` `ScheduleEvent.NotFound`) |
| `GET/POST /api/households/{householdId}/invitations` | list pending / invite by email (`email`, optional `memberId` of an unlinked member to become) |
| `GET/DELETE /api/households/{householdId}/invitations/{invitationId}` | read / revoke invitation |
| `GET /api/me/invitations` | pending invitations for the signed-in user's email |
| `POST /api/me/invitations/{invitationId}/acceptance` | join that household |

Try them with `src/LifePuzzle.Api/LifePuzzle.Api.http`.

## Authentication and access

Every endpoint except `/health` requires `Authorization: Bearer <Firebase ID token>`. Users sign in with Google through Firebase Authentication on the frontend; the API only validates the token (issuer and audience come from `Firebase:ProjectId`). There is no login code, password or user table in this service.

| Action | Member | Owner |
|---|---|---|
| Read the household, members, months, entries, settlement | ✔ | ✔ |
| Create/update/delete months, create the next month (`/months/next`), settle/reopen a month (`PUT …/status`) | ✔ | ✔ |
| Create/update/delete incomes, expenses | your own entries only | your own entries, plus those of unlinked members |
| Create/update/delete grocery lists and their items | ✔ | ✔ |
| Create/update/adjust/delete pantry items | ✔ | ✔ |
| Create/update/delete schedule events (for any member or the whole household) | ✔ | ✔ |
| Rename/delete the household | | ✔ |
| Create/rename/delete members, unlink a member's account | | ✔ |
| List/create/revoke invitations | | ✔ |

- Not a member → `404` (the household "doesn't exist" for you). Member attempting an owner action → `403`.
- Entry writes are checked in this order: `404` (month or entry missing), `403` `Entry.NotYourEntry` (on update both the entry's current member and the requested member must be allowed), `409` `Month.Settled`, then the participant validation (`400`). Reading entries is open to every member.
- **Creating households** is limited to the emails in `Households:CreatorEmails` (e.g. `Households__CreatorEmails__0=you@gmail.com`); empty means nobody. Invited people don't need to be on the list.
- **Invitations** are by email. After sign-in the frontend calls `GET /api/me/invitations` and `POST …/{invitationId}/acceptance` for each, so the invited person is simply in. Gmail addresses match regardless of dots, `+suffix` or `googlemail.com`. A shareable invite link is the frontend's deep link to an invitation id and only works for the invited email.

### Firebase setup

1. Create a Firebase project (or add Firebase to the Google Cloud project), enable **Authentication → Sign-in method → Google**.
2. Add the frontend's domain (and `localhost`) under **Authentication → Settings → Authorized domains**.
3. Give the API the project id: `Firebase__ProjectId=<project-id>`.

### Calling the API locally

There is deliberately no login bypass. Get an ID token from a signed-in frontend (browser console: `await firebase.auth().currentUser.getIdToken()`, or `await getAuth().currentUser.getIdToken()` with the modular SDK) and paste it into Swagger's **Authorize** button or the `@token` variable in `LifePuzzle.Api.http`. Tokens expire after an hour.

## Realtime updates

Grocery list and pantry changes are pushed over SignalR, so everyone looking at a list or the pantry sees changes without refreshing. Clients only *listen* on the hub; every change still goes through the REST endpoints above.

- **Hub:** `/hubs/households` (one connection for every household feature). Connect with `@microsoft/signalr` and `accessTokenFactory: () => getIdToken()`. Browsers can't put headers on a WebSocket, so the token travels as `?access_token=`; the API accepts a query-string token only under `/hubs`.
- **Subscribe:** after connecting (and after every reconnect) call `JoinHousehold(householdId)`, then refetch the list over REST to catch up on anything missed while disconnected. A non-member gets an error. `LeaveHousehold(householdId)` stops the events.
- **Events** (to everyone in the household, including the member who made the change):

| Event | Payload |
|---|---|
| `GroceryListCreated`, `GroceryListUpdated` | `GroceryListResponse` (`GroceryListUpdated` is also sent when the shopper is set or cleared, including by a put-away that clears it, and when the list's status actually changes between `Active` and `Done`, but not when the status is set to the value it already has; deleting a member clears their shopper in the database without an event, so clients refetch) |
| `GroceryListDeleted` | `{ householdId, groceryListId }` |
| `GroceryItemCreated`, `GroceryItemUpdated` | `GroceryItemResponse` (creating a list as a copy sends `GroceryListCreated` once, then `GroceryCategoryCreated` for each copied category in order, then `GroceryItemCreated` for each copied item in list order) |
| `GroceryItemDeleted` | `{ householdId, groceryListId, groceryItemId }` |
| `GroceryCategoryCreated` (also when an item create/update adds a new category; sent before that item's event) | `GroceryCategoryResponse` |
| `GroceryCategoryUpdated` (a rename) | `GroceryCategoryResponse`; no `GroceryItemUpdated` events follow, so clients should update the `category` name of that list's items that carried the old name |
| `GroceryCategoryDeleted` | `{ householdId, groceryListId, id }` (the remaining categories keep their relative order; clients renumber positions locally) |
| `GroceryCategoriesReordered` | `{ householdId, groceryListId, categories }` (all of the list's categories, in the new order) |
| `GroceryItemsReordered` | `{ householdId, groceryListId, items }`, the same body the move endpoint returns: the full `GroceryItemResponse` of every item in the target and source categories in the new order; upsert each by `id` |
| `PantryItemCreated`, `PantryItemUpdated` (also after an adjustment) | `PantryItemResponse` |
| `PantryItemDeleted` | `{ householdId, pantryItemId }` |

  Created/updated payloads are the same schemas as the REST responses (generated from Swagger), so the client can upsert by `id`; receiving its own change back is harmless. Concurrent edits to the same grocery item: last write wins. Pantry items reject a concurrent change with 409 instead. Whether a pantry item is expiring soon changes as days pass, without any event: clients refetch (e.g. on opening the pantry or Home) instead of waiting for a push.
- **Connection lifetime:** the server closes a connection when its token expires (Firebase: one hour), so someone removed from a household stops receiving updates; use `withAutomaticReconnect()` and a fresh token. Cloud Run also ends a connection at its request timeout.
- **One instance only.** Subscriptions live in the API process's memory, so the API must run as a single Cloud Run instance (`--max-instances 1`, below). Scaling out needs a SignalR backplane (e.g. Redis) first.

## Running locally

Requires:

- the .NET 10 SDK;
- a PostgreSQL instance (the Development settings expect `localhost:5432`, database `life_puzzle`, user and password `postgres`; `docker compose up db` starts one);
- a Firebase project with Google sign-in (see [Firebase setup](#firebase-setup)).

```bash
export Firebase__ProjectId=<your-firebase-project-id>
export Households__CreatorEmails__0=<your-google-email>
dotnet run --project src/LifePuzzle.Api   # http://localhost:5212
```

In the Development environment, pending EF Core migrations are applied automatically on startup, Swagger UI is available at `/swagger`, and CORS allows the frontend's dev server at `http://localhost:3000`. Other origins go in `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`, and so on.

## Running with Docker

```bash
FIREBASE_PROJECT_ID=<your-firebase-project-id> CREATOR_EMAIL=<your-google-email> docker compose up --build
```

Both values can also go in a `.env` file next to `docker-compose.yml` (it is git-ignored). Without `CREATOR_EMAIL`, nobody can create a household.

This builds the Api image from the root `Dockerfile` (multi-stage: SDK build/publish, ASP.NET runtime final image) and starts it alongside a PostgreSQL container, wired together via `docker-compose.yml`. The API is then available at `http://localhost:8080` (Swagger at `http://localhost:8080/swagger`); point the frontend's `VITE_API_BASE_URL` there.

To build just the image:

```bash
docker build -t lifepuzzle-api .
```

## Migrations

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project src/LifePuzzle.Infrastructure --startup-project src/LifePuzzle.Api --output-dir Persistence/Migrations
```

## Tests

```bash
dotnet test src/LifePuzzle.UnitTests
dotnet test src/LifePuzzle.IntegrationTests   # requires Docker (Testcontainers spins up real PostgreSQL)
```

### OpenAPI snapshot

`openapi/life-puzzle.json` is a committed snapshot of the API's OpenAPI document, so the frontend can sync its spec without a running backend. `OpenApiContractTests.SwaggerDocument_MatchesCommittedSnapshot` compares it byte for byte with the document the API generates, and fails when the API contract changes without the snapshot being updated.

After changing the contract, update the snapshot and commit it:

```bash
UPDATE_OPENAPI_SNAPSHOT=1 dotnet test src/LifePuzzle.IntegrationTests --filter "FullyQualifiedName~OpenApiContractTests"
```

An update run only writes the file; it doesn't check anything. Run the tests again without the variable to confirm they pass.

## Deploying to Google Cloud

The API runs on **Cloud Run** (`europe-west3`, Frankfurt), PostgreSQL on **Neon** (`aws-eu-central-1`, Frankfurt), the frontend on **Vercel**. Both backends are in Frankfurt because every query crosses between them.

### How it works

[`.github/workflows/ci-cd.yml`](.github/workflows/ci-cd.yml) runs on every pull request and every push to `main` (see the repository's **Actions** tab):

1. **test** (pull requests and `main`): build, unit and integration tests, shellcheck and the tests for the `deploy/` scripts.
2. **deploy** (`main` only, after `test`):
   1. Builds and pushes both images, tagged with the commit SHA.
   2. Runs the migrations as the Cloud Run job `lifepuzzle-migrations`, using Neon's direct connection.
   3. Deploys a new revision of the `lifepuzzle-api` service.

   If the migrations fail, the API isn't deployed.

GitHub signs in to Google Cloud without a stored key (Workload Identity Federation). Only this repository's `main` branch can do so, and only as the `lifepuzzle-deployer` service account. That account can push images and deploy, but can't read any secret.

| Identity | Can |
|---|---|
| `lifepuzzle-api` (service runtime) | read secret `neon-pooled-connection` |
| `lifepuzzle-migrations` (job runtime) | read secret `neon-direct-connection` |
| `lifepuzzle-deployer` (GitHub Actions) | push to Artifact Registry `lifepuzzle`, administer Cloud Run, run as the two accounts above |
| Neon role `lifepuzzle_app` (the API) | read and write data; no schema changes |
| Neon owner role (migrations) | everything |

Migrations never run at API startup outside Development, so API instances can't race each other.

### First-time setup

Do these steps once, in this order, in a Bash terminal (Linux, macOS or WSL) at the root of your clone (or fork) of this repository. You need the [`gcloud`](https://cloud.google.com/sdk/docs/install) and [`gh`](https://cli.github.com) CLIs, Docker, and accounts on Neon, Google Cloud and GitHub. Passwords and connection strings are typed into hidden prompts or kept in a temporary note. They never go into the repository or a chat.

**Two Google projects, on purpose.** The API runs in its **own Google Cloud project** on a **Free Trial** billing account. A trial account is never charged: when its 90 days or $300 of credit run out, the project simply stops unless you choose to upgrade it. The **Firebase project** is used only for sign-in and stays on the free Spark plan. The API checks Firebase sign-in tokens without needing the two projects to be linked.

#### 1. Database user for the API (Neon, about 5 min)

The API doesn't use Neon's owner account. It uses a user called `lifepuzzle_app`, which can read and write data but can't drop tables.

1. **Get the owner's connection URL.** Create a Neon project in AWS Frankfurt (`aws-eu-central-1`) with Postgres 16, or open your existing one. Neon console → your project → **Connect**. Set:
   - your production branch;
   - the database the API should use (for example `life-puzzle`);
   - role `neondb_owner` (or whichever owner role it lists);
   - **Connection pooling off**.

   Copy the `postgresql://…` URL it shows.
2. **Run the setup script:**

   ```bash
   APP_PASSWORD=$(openssl rand -base64 24 | tr -d '/+=')
   echo "$APP_PASSWORD"
   docker run --rm -i postgres:16-alpine psql "<the URL you copied>" -v app_password="$APP_PASSWORD" -f - < deploy/neon-setup.sql
   ```

   - The first line makes up a random password; the second prints it. **Save it in your password manager** as "Neon lifepuzzle_app".
   - The last line runs [`deploy/neon-setup.sql`](deploy/neon-setup.sql). It prints lines like `CREATE ROLE` and `GRANT`, and no `ERROR`.
   - You can run it again at any time; running it with a new password changes the password. Tables that later migrations create are granted to `lifepuzzle_app` automatically.

#### 2. Two connection strings (Neon, about 5 min)

Put these in a temporary note; you'll paste them in step 4 and then delete the note. In the **Connect** dialog, switch the snippet dropdown to **.NET**, because the API needs the `Host=…;Database=…;` form, not the URL.

- **A. Direct, used by migrations:**
  - Settings: pooling **off**, the owner role.
  - Copy the .NET string, then add `;Timeout=30` to the end.
- **B. Pooled, used by the API:**
  - Settings: pooling **on** (the host now contains `-pooler`).
  - Copy the .NET string. Change `Username=` to `lifepuzzle_app`, and set `Password=` to the password from step 1.
  - Add `;Timeout=30` to the end.

If a string doesn't already contain `SSL Mode`, also add `;SSL Mode=Require`. The timeout covers Neon waking up after being idle.

#### 3. Google Cloud project on the Free Trial (about 5 min)

1. Open https://console.cloud.google.com.
   - If you've never used Google Cloud, accept the **Free Trial** offer. It asks for a card to verify your identity; that's a temporary hold, not a charge.
   - **Don't click "Activate full account"**. Staying on the trial is what guarantees no charges.
2. Create a new project, for example named `life-puzzle-api` (project picker at the top → **New project**). Write down its **Project ID**.
3. Check that the project uses the trial billing account: **Billing** in the left menu should show "My Billing Account" (the trial). If it says the project has no billing account, choose **Link a billing account** and pick the trial account.

#### 4. Set up the Google Cloud project (about 10 min)

You need your **Firebase** project id too. It's in the Firebase console → ⚙️ **Project settings** → **Project ID**, and it's the same value as the frontend's `VITE_FIREBASE_PROJECT_ID`.

```bash
gcloud auth login
gcloud config set project <the new project's id>
FIREBASE_PROJECT_ID=<your Firebase project id> deploy/bootstrap.sh
```

- `gcloud auth login` opens a browser; sign in with the Google account you used in step 3.
- [`deploy/bootstrap.sh`](deploy/bootstrap.sh) asks three things:

  | Prompt | Answer |
  |---|---|
  | `Paste neon-pooled-connection` | string **B**. Nothing appears as you paste; that's intentional. Press Enter. |
  | `Paste neon-direct-connection` | string **A**, then Enter. |
  | `Create the GitHub environment and set these variables with gh?` | `y` |

- Everything else is automatic. It prints `+ created …` or `✓ exists …` lines for each step:
  - billing check;
  - APIs;
  - secrets;
  - image repository, which keeps the 10 most recent versions of each image;
  - service accounts and their permissions;
  - the keyless sign-in GitHub uses to deploy.
- It never prints your passwords. It can be re-run; when it asks whether to add a new version of an existing secret, answer `N` unless you're changing it.

Now delete the temporary note from step 2.

#### 5. Two settings in GitHub (about 3 min)

Go to the repository on GitHub → **Settings → Environments → production** (`https://github.com/<owner>/<repo>/settings/environments`). Step 4 created it, and it only allows deploys from `main`.

- **Environment secrets → Add secret:**
  - name `HOUSEHOLD_CREATOR_EMAILS`;
  - value: your Google email (comma-separate several). These people may create households.
  - It's a secret, not a variable, because the repository's Actions logs are public and GitHub masks secrets as `***`.
- **Environment variables → Add variable:**
  - name `CORS_ALLOWED_ORIGINS`;
  - value: the frontend's address, e.g. `https://<app>.vercel.app`.
  - Skip this until the frontend is hosted. With none set, browsers can't call the API.

Step 4 already set these variables:

| Name | Value |
|---|---|
| `GCP_PROJECT_ID` | the new Google Cloud project |
| `GCP_REGION` | `europe-west3` |
| `GCP_WORKLOAD_IDENTITY_PROVIDER` | printed by `bootstrap.sh` |
| `GCP_DEPLOYER_SERVICE_ACCOUNT` | printed by `bootstrap.sh` |
| `FIREBASE_PROJECT_ID` | your Firebase project |

#### 6. Deploy

Merge to `main`. The first run takes about 5 minutes and creates the migration job and the API service. The run's summary in the Actions tab shows the API's URL. Check two things:
- `<url>/health` should return `200`;
- `<url>/api/households` without a sign-in should return `401`.

When the frontend has a hosted address:
- add it to `CORS_ALLOWED_ORIGINS`;
- add its domain in Firebase → **Authentication → Settings → Authorized domains**.

**When the trial ends** (90 days or $300, whichever comes first), the API stops. You'll get email warnings first. Then you can either upgrade that billing account, with a budget alert, or move the API elsewhere. The Neon database is unaffected either way.

### Day to day

- **Deploying:** merge to `main`. Deploys run one at a time, in order.
- **Rolling back:** point traffic at an earlier revision:

  ```bash
  gcloud run revisions list --service lifepuzzle-api --region europe-west3
  gcloud run services update-traffic lifepuzzle-api --to-revisions <revision>=100 --region europe-west3
  ```

  This doesn't undo migrations. The next merge to `main` deploys and sends all traffic to the new revision again; to undo the rollback without a merge, run `gcloud run services update-traffic lifepuzzle-api --to-latest --region europe-west3`.
- **Rotating a Neon password:** change it in Neon, or re-run `neon-setup.sql` for `lifepuzzle_app`. Then add a new secret version, either with `deploy/bootstrap.sh` (answer `y` for that secret) or with `printf '%s' '<connection string>' | gcloud secrets versions add neon-pooled-connection --data-file=-`. Finally re-run the last workflow run. Cloud Run reads `:latest` when it deploys a revision.
- **Writing migrations:** migrations run before the new revision goes live, while the old revision is still serving requests. Don't drop or rename a column or table the running code uses. Stop using it in one merge, and remove it in a later one.
- **Cold starts:** after a while without traffic, the first request can take a few seconds while Cloud Run and Neon both wake up. `--min-instances 1` removes the Cloud Run part, at a monthly cost.
- **Logs:** Cloud Run → `lifepuzzle-api` → Logs. Outside Development the API writes JSON, so fields such as the category and scopes can be searched.

### Cloud Run settings and why

- `--allow-unauthenticated` only means Cloud Run itself doesn't check Google IAM. The API requires a Firebase sign-in on every request except `/health`.
- The container listens on port 8080 (Cloud Run's default). `/health` is the startup and liveness probe. It doesn't touch the database, so probes don't keep Neon awake.
- HTTPS is terminated by Cloud Run. The app reads `X-Forwarded-Proto` and `X-Forwarded-For`, and doesn't redirect to HTTPS itself.
- `--max-instances 1` keeps every realtime subscriber on the same instance (see [Realtime updates](#realtime-updates)). `--timeout 3600` lets a realtime connection live for the full hour its token is valid, instead of Cloud Run's 5-minute default.
- **Frontend origins** come from `CORS_ALLOWED_ORIGINS`. With none configured, browsers can't call the API cross-origin.
