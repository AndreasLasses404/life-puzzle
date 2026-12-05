# Month Status, Copy Previous Month and Own-Entry Restriction Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Months carry a New/Open/Settled status (settling locks a month), a household can create its next month by copying the latest one, and members write only their own incomes and expenses.

**Architecture:** Status lives on the `Month` aggregate and changes only through domain methods. Application services enforce the lock (`409 Month.Settled`) and the entry ownership rule (`403 Entry.NotYourEntry`, via one shared `EntryWriteAccess` helper). Two new services — `SetMonthStatusService` and `CreateNextMonthService` — back two new endpoints. One EF migration adds the columns.

**Tech Stack:** .NET 10 minimal API, EF Core + PostgreSQL, xUnit + Moq, WebApplicationFactory + Testcontainers.

**Spec:** `docs/superpowers/specs/2026-12-05-month-status-and-copy-design.md`

## Global Constraints

- Follow README conventions: one query/service per endpoint (`Services/<Feature>/` with command, interface and service), `Result<T>` instead of exceptions for expected failures, repositories own all database access, household-scoped routes guarded by `RequireHouseholdMember()`, DataAnnotations on request DTOs.
- Settlement stays computed on read; nothing about settlements or transfers is stored. No per-transfer paid flags.
- Status is stored as text. Existing months migrate as `Open`. `CopiedFromMonthId` is a nullable FK to `Months` with `ON DELETE SET NULL`.
- Check order for entry writes: 404 (month, entry) → 403 → 409 `Month.Settled` → participant validation.
- Work on a feature branch; commit the spec and plan first.

## Review Focus

- A settled month changes nothing on any write (month PUT/DELETE, entry POST/PUT/DELETE) and reads still return the same settlement.
- Owner vs. member vs. linked vs. unlinked ownership matrix, including update checking both the current and the requested member.
- `/months/next` copies from the latest month whatever its status, never touches the source, and a concurrent duplicate is `409`, not `500`.
- Deleting the source month (or the household) works when copies exist.
- Existing months become `Open` in the migration; new months start `New`.

---

### Task 1: Docs, domain status and lock

**Files:**
- Create: `docs/superpowers/specs/2026-12-05-month-status-and-copy-design.md`, `docs/superpowers/plans/2026-12-05-month-status-and-copy.md`
- Create: `src/LifePuzzle.Domain/Months/MonthStatus.cs`
- Modify: `src/LifePuzzle.Domain/Months/Month.cs`
- Test: `src/LifePuzzle.UnitTests/Domain/MonthTests.cs`

**Interfaces:**
- Produces: `MonthStatus { New, Open, Settled }`; `Month.Status`, `Month.SettledAtUtc`, `Month.CopiedFromMonthId`, `Month.IsSettled`; `Month.Create(householdId, year, month, foodBudget, participantIds, copiedFromMonthId = null)`; `Month.MarkEdited()`, `Month.Settle(DateTimeOffset)`, `Month.Reopen()`. `Update` and `MarkEdited` throw `DomainException` when settled.

- [ ] **Step 1:** Write failing `MonthTests`: Create starts New; MarkEdited New → Open and Open stays Open; Settle sets status and time and is idempotent; Reopen clears the time; `Update`/`MarkEdited` on a settled month throw and change nothing; Update works again after Reopen.
- [ ] **Step 2:** Implement `MonthStatus` and the `Month` members. Run `dotnet test src/LifePuzzle.UnitTests`.
- [ ] **Step 3:** Commit (`docs: spec and plan for month status and copy`, `feat(domain): month status, settle and reopen`).

### Task 2: Persistence

**Files:**
- Modify: `src/LifePuzzle.Infrastructure/Persistence/Configurations/MonthConfiguration.cs`, `Persistence/Repositories/MonthRepository.cs`
- Modify: `src/LifePuzzle.Application/Repositories/IMonthRepository.cs`
- Create: migration `AddMonthStatusAndCopy` (+ designer), update `AppDbContextModelSnapshot.cs`

**Interfaces:**
- Produces: `IMonthRepository.GetLatestAsync(Guid householdId, CancellationToken) : Task<Month?>` — latest by year then month, untracked.

- [ ] **Step 1:** Map `Status` with `HasConversion<string>()`, `HasMaxLength(20)`; map the self-referencing `CopiedFromMonthId` with `OnDelete(DeleteBehavior.SetNull)`.
- [ ] **Step 2:** Add the migration: `dotnet ef migrations add AddMonthStatusAndCopy --project src/LifePuzzle.Infrastructure --startup-project src/LifePuzzle.Api --output-dir Persistence/Migrations`. The `Status` column is added with default `Open` (so existing months become Open) and the default is dropped right after, because every insert sets the status explicitly.
- [ ] **Step 3:** Implement `GetLatestAsync`. Commit.

### Task 3: Contracts, errors, mapping

**Files:**
- Modify: `Contracts/Months/MonthResponse.cs`, `MonthDetailResponse.cs`; create `Contracts/Months/SetMonthStatusRequest.cs`
- Modify: `Application/Mapping/MonthMapping.cs`, `Common/Errors/MonthErrors.cs`, `EntryErrors.cs`

**Interfaces:**
- Produces: `MonthResponse`/`MonthDetailResponse` with `string Status`, `DateTimeOffset? SettledAtUtc`, `Guid? CopiedFromMonthId`; `SetMonthStatusRequest.Status` (`[Required]`, `[AllowedValues("Open", "Settled")]`); `MonthErrors.Settled()` (409 `Month.Settled`), `NoPreviousMonth()` (409), `NextMonthOutOfRange()` (400), `InvalidStatus()` (400); `EntryErrors.NotYourEntry()` (403 `Entry.NotYourEntry`).

- [ ] **Step 1:** Add the fields and errors; map them in both `ToResponse` and `ToDetailResponse`. Commit.

### Task 4: Settled lock and status transitions in the existing services

**Files:**
- Modify: `UpdateMonthService`, `DeleteMonthService`
- Test: `UpdateMonthServiceTests`, new `DeleteMonthServiceTests`

- [ ] **Step 1:** Failing unit tests: settled month → `Month.Settled` and no save; successful update moves New → Open; open stays open.
- [ ] **Step 2:** After the 404 check, return `MonthErrors.Settled()` for a settled month; after `month.Update(...)` call `month.MarkEdited()`. Commit.

### Task 5: Entry ownership, lock and Open transition

**Files:**
- Create: `Application/Common/EntryWriteAccess.cs`; register it scoped in `DependencyInjection.cs`
- Modify: `CreateMonthEntryService`, `UpdateMonthEntryService`, `DeleteMonthEntryService`
- Test: new `EntryWriteAccessTests`, `DeleteMonthEntryServiceTests`; update `CreateMonthEntryServiceTests`, `UpdateMonthEntryServiceTests`

**Interfaces:**
- Produces: `EntryWriteAccess(IMemberRepository, ICurrentUser).CheckAsync(householdId, entryMemberId, ct) : Task<Error?>` — null when the caller's own member, or the owner and the member exists and is unlinked; `Household.NotFound` for a missing membership; otherwise `Entry.NotYourEntry`.

- [ ] **Step 1:** Failing unit tests for the matrix (member/owner × own/linked/unlinked/unknown), the check order, `Month.Settled`, and the New → Open transition.
- [ ] **Step 2:** In each service, after the 404 checks: `writeAccess.CheckAsync` (update checks the entry's current member, then the requested one), then the settled check, then participant validation, then `month.MarkEdited()` before saving. Commit.

### Task 6: Status endpoint and next-month endpoint

**Files:**
- Create: `Services/SetMonthStatus/{SetMonthStatusCommand,ISetMonthStatusService,SetMonthStatusService}.cs`, `Services/CreateNextMonth/{CreateNextMonthCommand,ICreateNextMonthService,CreateNextMonthService}.cs`
- Modify: `DependencyInjection.cs`, `Api/Endpoints/Months/MonthEndpoints.cs`, `Api/Endpoints/Entries/MonthEntryEndpoints.cs` (document 403/409)
- Test: new `SetMonthStatusServiceTests`, `CreateNextMonthServiceTests`

**Interfaces:**
- Produces: `PUT /api/households/{householdId}/months/{monthId}/status` (`SetMonthStatus`) and `POST /api/households/{householdId}/months/next` (`CreateNextMonth`, `201` + `Location` to `GetMonthById`).

- [ ] **Step 1:** Failing unit tests: set status (Settled stamps `TimeProvider` time, Open clears it, repeat is a no-op, New/unknown rejected, unknown month 404); next month (copy of budget, participants and entries with new ids; December rollover; any source status; no months → 409; after 2100-12 → 400; save conflict → 409 `Month.AlreadyExists`).
- [ ] **Step 2:** Implement both services. `CreateNextMonthService` adds the new month and copied entries and saves once through the shared unit of work.
- [ ] **Step 3:** Map the endpoints. Commit.

### Task 7: Integration tests

**Files:**
- Modify: `IntegrationTests/ApiClientExtensions.cs` (status, next-month, error-code and join-as-member helpers), `Platform/OpenApiContractTests.cs`, `Auth/UnlinkMemberTests.cs` (the wife now writes her own entry)
- Create: `Months/MonthStatusTests.cs`, `Months/NextMonthEndpointTests.cs`, `Entries/MonthEntryOwnershipTests.cs`

- [ ] **Step 1:** Status transitions through every edit endpoint; settle/reopen; the lock on every write and the reopened month working again; unchanged reads on a settled month; status 400/404.
- [ ] **Step 2:** `/months/next`: copy, rollover, latest-by-year-then-month, any status, 409/400, any member, concurrency, source-month and household deletion.
- [ ] **Step 3:** Ownership matrix (non-owner own/other linked/other unlinked; owner own/unlinked/other linked), check order, reads open to everyone.
- [ ] **Step 4:** OpenAPI contract: `status` required and non-null, `settledAtUtc` and `copiedFromMonthId` nullable on both responses; the two new routes exist.
- [ ] **Step 5:** Run `dotnet test src/LifePuzzle.UnitTests` and `dotnet test src/LifePuzzle.IntegrationTests` (needs Docker). Commit.

### Task 8: README

- [ ] **Step 1:** Endpoint table (status, `/months/next`, the Settled lock), access table (own entries plus the owner for unlinked members), Domain section, and the settlement paragraph (Settled means the month's transfers are done). Commit.
