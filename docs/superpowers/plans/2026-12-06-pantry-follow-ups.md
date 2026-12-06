# Pantry Follow-ups Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Pantry items report `daysUntilExpiry` / `isExpiringSoon`, the list filters on `expiringSoon`, `needsAttention` and `storagePlace`, free-text `location` becomes a fixed `storagePlace`, and freezer items can carry an optional `frozenOn` date.

**Architecture:** Expiry rules live on `PantryItem` (one `ExpiringSoonDays` constant, date maths taking `today`). Application code passes today's UTC date from `TimeProvider` into `PantryMapping.ToResponse` and a cutoff date into the repository filter, which mirrors the rule as an EF expression. One migration swaps `Location` for `StoragePlace` and adds `FrozenOn`.

**Tech Stack:** .NET 10 minimal API, EF Core + PostgreSQL, xUnit + Moq, WebApplicationFactory + Testcontainers.

**Spec:** `docs/superpowers/specs/2026-12-06-pantry-follow-ups-design.md`

## Global Constraints

- Follow README conventions: one query/service per endpoint, `Result<T>` for expected failures, repositories own all database access, DataAnnotations on request DTOs, `DomainException` for domain rules.
- No pantry code reads the clock except through the injected `TimeProvider` (no `DateTime.Now/UtcNow`, `DateTimeOffset.UtcNow`). The clock is never called inside an EF expression.
- Out of scope: barcode, per-household window or time zone, push alerts, extra places, automatic `frozenOn` changes, frontend.

## Review Focus

- `daysUntilExpiry` / `isExpiringSoon` at -1, 0, +3, +4 and without a date; one constant for the 3.
- `needsAttention`: each item once, `totalCount` correct, order expiring-by-date then low-stock-by-name; ordering translates to SQL on Postgres.
- Filters AND together; unknown `storagePlace` (query or body) is 400, not 500.
- Migration maps `fridge`/`freezer`/`cupboard` ignoring case and trimming, other rows null, then drops `Location`; `Down()` restores text.
- `frozenOn` without Freezer is 400 on create and update.

---

### Task 1: Docs and domain

**Files:**
- Create: `docs/superpowers/specs/2026-12-06-pantry-follow-ups-design.md`, `docs/superpowers/plans/2026-12-06-pantry-follow-ups.md`
- Create: `src/LifePuzzle.Domain/Pantry/StoragePlace.cs`
- Modify: `src/LifePuzzle.Domain/Pantry/PantryItem.cs`
- Test: `src/LifePuzzle.UnitTests/Domain/PantryItemTests.cs`

**Interfaces:**
- Produces: `StoragePlace { Fridge, Freezer, Cupboard }`; `PantryItem.StoragePlace`, `PantryItem.FrozenOn`, `PantryItem.ExpiringSoonDays = 3`, `DaysUntilExpiry(DateOnly today)`, `IsExpiringSoon(DateOnly today)`; `Create/Update(name, quantity, unit, storagePlace, frozenOn, bestBefore, lowStockThreshold)`.

- [ ] Write failing tests: expiry matrix (none, -1, 0, +3, +4), frozen-on rule (Freezer ok, Fridge/none throws `DomainException`, null ok).
- [ ] Implement, remove `Location` and `MaxLocationLength`, adapt existing tests from `location` to `storagePlace`.
- [ ] Run `dotnet test src/LifePuzzle.UnitTests --filter PantryItemTests`; commit.

### Task 2: Contracts, mapping and application

**Files:**
- Modify: `src/LifePuzzle.Contracts/Pantry/{PantryItemResponse,CreatePantryItemRequest,UpdatePantryItemRequest}.cs`
- Modify: `src/LifePuzzle.Application/Mapping/PantryMapping.cs`, `Repositories/IPantryItemRepository.cs`
- Modify: GetPantryItemById/GetPantryItems queries; Create/Update/Adjust pantry-item services; `PutAwayGroceryListService`
- Test: `src/LifePuzzle.UnitTests/Application/Services/{AdjustPantryItemServiceTests,PutAwayGroceryListServiceTests}.cs`

**Interfaces:**
- Produces: `PantryMapping.ToResponse(item, DateOnly today)`; `PantryItemFilter(bool LowStock, bool ExpiringSoon, bool NeedsAttention, StoragePlace? StoragePlace, DateOnly ExpiryCutoff)`; `GetPagedAsync(householdId, PantryItemFilter, skip, take, ct)`.

- [ ] Contracts: drop `Location`; add `StoragePlace` (`[AllowedValues("Fridge", "Freezer", "Cupboard", null)]` on requests, allowed values in the response XML doc), `FrozenOn`, `DaysUntilExpiry`, `IsExpiringSoon`.
- [ ] Inject `TimeProvider` into the six response builders; parse `StoragePlace` string to enum in create/update.
- [ ] Update unit tests (reuse the `FixedTimeProvider` pattern from `SetMonthStatusServiceTests`); run `dotnet test src/LifePuzzle.UnitTests`; commit.

### Task 3: Persistence and migration

**Files:**
- Modify: `src/LifePuzzle.Infrastructure/Persistence/Configurations/PantryItemConfiguration.cs`, `Repositories/PantryItemRepository.cs`
- Create: migration `PantryStoragePlaceAndFrozenOn` via `dotnet ef migrations add` (then add the `Sql` mapping by hand between `AddColumn` and `DropColumn`; `Down()` copies `StoragePlace` back into `Location`).

- [ ] Configuration: string conversion with max length 20, `FrozenOn`, no `Location`.
- [ ] Repository: `IsExpiringSoon(cutoff)` expression, AND-ed filters, `needsAttention` ordering.
- [ ] Generate and edit the migration; commit.

### Task 4: Endpoint

**Files:**
- Modify: `src/LifePuzzle.Api/Endpoints/Pantry/PantryItemEndpoints.cs`

- [ ] Add `expiringSoon`, `needsAttention`, `string? storagePlace` query parameters (parsed in `GetPantryItemsQuery`; unknown place is 400). Request DTOs also implement `IValidatableObject` so `frozenOn` without Freezer is 400. Check `OpenApiContractTests`.

### Task 5: Integration tests, README, http file

**Files:**
- Modify: `src/LifePuzzle.IntegrationTests/Pantry/PantryItemsEndpointsTests.cs`, `Realtime/HouseholdHubTests.cs`, `GroceryLists/PantryLinkTests.cs`, `ApiClientExtensions.cs`
- Modify: `README.md`, `src/LifePuzzle.Api/LifePuzzle.Api.http`

- [ ] Tests: `expiringSoon`; `needsAttention` incl. an item both low and expiring counted once, ordering and `totalCount`; `storagePlace` filter and 400; invalid body place 400; `frozenOn` accepted for Freezer, 400 otherwise; combined filters.
- [ ] README (Pantry bullet, endpoint row, realtime note) and `.http` examples.
- [ ] Run `dotnet test src/LifePuzzle.UnitTests` and `dotnet test src/LifePuzzle.IntegrationTests`; commit.
