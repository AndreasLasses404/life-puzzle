# LifePuzzle

A household budgeting API (.NET 10 minimal API, REST, SOLID, Clean Architecture). Household members record each month's incomes, expenses and food budget; the API calculates the transfers that leave every participant with the same amount after all expenses and their food-account share are paid.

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
- **Grocery lists** belong to a household; any member can create lists and add, edit, tick off or remove items. An item can carry an optional aisle `category` (`Produce`, `Bakery`, `MeatAndFish`, `Dairy`, `Frozen`, `DryGoods`, `Snacks`, `Drinks`, `Household` or `Other`) so a client can group the list; the server does not sort or filter by it. A list can record which member is out shopping (`shopperMemberId`, one optional member per list; it is cleared when that member is deleted and by a successful put-away). Changes are pushed live to the other members (see [Realtime updates](#realtime-updates)).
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
| `GET/POST /api/households/{householdId}/months` | list (newest first) / create (`year`, `month`, `foodBudget`, optional `participantIds` — defaults to the household's `Adult` members; children can be listed explicitly) |
| `POST /api/households/{householdId}/months/next` | no body; create the calendar month after the latest month as a copy of it (food budget, participants, incomes, expenses): `201` with status `New` and `copiedFromMonthId`; `409` (`Month.NoPreviousMonth`) when the household has no months, `400` past 2100-12 |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}` | detail with `status`, `settledAtUtc`, `copiedFromMonthId`, incomes, expenses and settlement / replace `foodBudget` + `participantIds` / delete (`PUT` and `DELETE` return `409` `Month.Settled` while the month is Settled) |
| `PUT /api/households/{householdId}/months/{monthId}/status` | `{ "status": "Settled" }` marks the month's transfers as done and locks it (`settledAtUtc` is set); `{ "status": "Open" }` reopens it. Any other status, including `New`, is `400` |
| `GET /api/households/{householdId}/months/{monthId}/settlement` | settlement only |
| `GET/POST /api/households/{householdId}/months/{monthId}/incomes` | list / add income (own entries; the owner also for unlinked members; `409` `Month.Settled` while Settled) |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}/incomes/{incomeId}` | read / replace / delete income (same rules) |
| `GET/POST /api/households/{householdId}/months/{monthId}/expenses` | list / add expense (same rules) |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}/expenses/{expenseId}` | read / replace / delete expense (same rules) |
| `GET/POST /api/households/{householdId}/grocery-lists` | list (newest first; each with `shopperMemberId`) / create (`name`) |
| `GET/PUT/DELETE /api/households/{householdId}/grocery-lists/{groceryListId}` | detail with all items (oldest first, at most 500) and `shopperMemberId` / rename (`name` only; leaves the shopper unchanged) / delete (with its items) |
| `PUT /api/households/{householdId}/grocery-lists/{groceryListId}/shopper` | set who is shopping: `{ "memberId": <guid or null> }`, null clears it; any member may call it; returns the updated list. 400 if `memberId` is not a member of this household |
| `GET/POST /api/households/{householdId}/grocery-lists/{groceryListId}/items` | list / add item (`name`, optional `quantity` such as "500 g", optional `category`; an unknown category is 400) |
| `GET/PUT/DELETE /api/households/{householdId}/grocery-lists/{groceryListId}/items/{groceryItemId}` | read / replace (`name`, `quantity`, `isChecked`, `category`, `pantryItemId`, `pantryQuantity`; an omitted `category` clears it) / delete item |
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
2. Add the Vercel domain (and `localhost`) under **Authentication → Settings → Authorized domains**.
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
| `GroceryListCreated`, `GroceryListUpdated` | `GroceryListResponse` (`GroceryListUpdated` is also sent when the shopper is set or cleared, including by a put-away that clears it; deleting a member clears their shopper in the database without an event, so clients refetch) |
| `GroceryListDeleted` | `{ householdId, groceryListId }` |
| `GroceryItemCreated`, `GroceryItemUpdated` | `GroceryItemResponse` |
| `GroceryItemDeleted` | `{ householdId, groceryListId, groceryItemId }` |
| `PantryItemCreated`, `PantryItemUpdated` (also after an adjustment) | `PantryItemResponse` |
| `PantryItemDeleted` | `{ householdId, pantryItemId }` |

  Created/updated payloads are the same schemas as the REST responses (generated from Swagger), so the client can upsert by `id`; receiving its own change back is harmless. Concurrent edits to the same grocery item: last write wins. Pantry items reject a concurrent change with 409 instead. Whether a pantry item is expiring soon changes as days pass, without any event: clients refetch (e.g. on opening the pantry or Home) instead of waiting for a push.
- **Connection lifetime:** the server closes a connection when its token expires (Firebase: one hour), so someone removed from a household stops receiving updates; use `withAutomaticReconnect()` and a fresh token. Cloud Run also ends a connection at its request timeout.
- **One instance only.** Subscriptions live in the API process's memory, so the API must run as a single Cloud Run instance (`--max-instances 1`, below). Scaling out needs a SignalR backplane (e.g. Redis) first.

## Running locally

Requires the .NET 10 SDK and a PostgreSQL instance.

```bash
export Firebase__ProjectId=<your-firebase-project-id>
export Households__CreatorEmails__0=<your-google-email>
dotnet run --project src/LifePuzzle.Api   # Development settings point at a local PostgreSQL
```

In the Development environment, pending EF Core migrations are applied automatically on startup, and Swagger UI is available at `/swagger`.

## Running with Docker

```bash
FIREBASE_PROJECT_ID=<your-firebase-project-id> docker compose up --build
```

This builds the Api image from the root `Dockerfile` (multi-stage: SDK build/publish, ASP.NET runtime final image) and starts it alongside a PostgreSQL container, wired together via `docker-compose.yml`. The API is then available at `http://localhost:8080` (Swagger at `http://localhost:8080/swagger`).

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

## Deploying to Google Cloud

Target setup: the API on **Cloud Run**, PostgreSQL on **Neon**, the frontend on **Vercel**. Put Cloud Run in the same region as the Neon project.

### Prerequisites

- A Google Cloud project with Artifact Registry, Cloud Run and Secret Manager enabled.
- A Neon project. Copy both connection strings and add `SSL Mode=Require;Timeout=30` to each (the timeout covers Neon waking up from idle):
  - **pooled** (host contains `-pooler`) — used by the API,
  - **direct** — used by migrations.
- Secrets in Secret Manager:

```bash
printf '%s' "<pooled connection string>" | gcloud secrets create neon-pooled-connection --data-file=-
printf '%s' "<direct connection string>" | gcloud secrets create neon-direct-connection --data-file=-
```

### Build and push the images

```bash
REPO=<region>-docker.pkg.dev/<project>/<repository>
docker build -t $REPO/lifepuzzle-api .
docker build --target migrations -t $REPO/lifepuzzle-migrations .
docker push $REPO/lifepuzzle-api
docker push $REPO/lifepuzzle-migrations
```

### Apply migrations (before each deploy that adds migrations)

```bash
gcloud run jobs deploy lifepuzzle-migrations --image $REPO/lifepuzzle-migrations --region <region> \
  --set-secrets MIGRATIONS_CONNECTION_STRING=neon-direct-connection:latest
gcloud run jobs execute lifepuzzle-migrations --region <region> --wait
```

Migrations never run at API startup outside Development, so several API instances can't race each other.

### Deploy the API

```bash
gcloud run deploy lifepuzzle-api --image $REPO/lifepuzzle-api --region <region> --allow-unauthenticated \
  --max-instances 1 --timeout 3600 \
  --set-secrets ConnectionStrings__DefaultConnection=neon-pooled-connection:latest \
  --set-env-vars Firebase__ProjectId=<project-id>,Cors__AllowedOrigins__0=https://<your-app>.vercel.app,Households__CreatorEmails__0=<your-google-email>
```

- `--allow-unauthenticated` only means Cloud Run itself doesn't check Google IAM; the API requires a Firebase sign-in on every request except `/health`.
- The container listens on port 8080 (Cloud Run's default). Use `/health` as the startup/liveness probe; it doesn't touch the database, so probes don't keep Neon awake.
- HTTPS is terminated by Cloud Run; the app reads `X-Forwarded-Proto`/`X-Forwarded-For` and does not redirect to HTTPS itself.
- `--max-instances 1` keeps every realtime subscriber on the same instance (see [Realtime updates](#realtime-updates)); `--timeout 3600` lets a realtime connection live for the full hour its token is valid instead of Cloud Run's 5-minute default.
- More frontend origins: `Cors__AllowedOrigins__1=…`, and so on. With no origins configured, browsers can't call the API cross-origin.
