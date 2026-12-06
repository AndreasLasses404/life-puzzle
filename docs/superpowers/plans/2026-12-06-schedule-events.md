# Schedule Events Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Household members add, edit and delete calendar events (one member or the whole household, timed or all-day, optionally repeating weekly) and read every occurrence in a date range filtered by member.

**Architecture:** `ScheduleEvent` is a domain entity with floating wall-clock `DateTime`s. A pure `ScheduleOccurrenceExpander` turns events into occurrences; `GetScheduleEventsQuery` loads candidates with one SQL query, expands, sorts and pages in memory. Client-triggerable validation lives in `ScheduleEventRules` and the services (`Error.Validation` → 400). One migration adds the table.

**Tech Stack:** .NET 10 minimal API, EF Core + PostgreSQL, xUnit + Moq, WebApplicationFactory + Testcontainers.

**Spec:** `docs/superpowers/specs/2026-12-06-schedule-events-design.md`

## Global Constraints

- Follow README conventions: one query/service per endpoint, `Result<T>` with `Error.NotFound/Validation`, repositories own DB access, DataAnnotations on Contracts DTOs, one `IEndpoint` class, `.RequireHouseholdMember()`.
- Times are wall-clock local date-times (`DateTimeKind.Unspecified`), `timestamp without time zone`; no time zone, no UTC conversion; offset/`Z` input is 400.
- `DomainException` is not a 400: all client-triggerable rules are checked in `ScheduleEventRules`/services; domain guards are programming-error checks.
- Weekly recurrence only; no exceptions per occurrence; occurrences ≤ 24 h; any member may write any event; no realtime.
- Work on the task branch; commit the spec and plan first.

## Review Focus

- Occurrence expansion: overlap rule `occStart < rangeEnd && occEnd > rangeStart`, occurrence starting before `from`, `repeatUntil` inclusive, 08:00 stays 08:00 over DST.
- Ordering (`start`, `end`, `title`, `scheduleEventId`) and paging on the expanded list with the right `totalCount`.
- Member filter includes household-wide events; other households never leak.
- Every client-triggerable invalid input is a 400, never a 500 (notably `Z`/offset times).
- Deleting a member with events returns 204; events for them are deleted, ones they created keep a null `createdByMemberId`.

---

### Task 1: Docs, domain entity and expander

**Files:**
- Create: the spec and this plan
- Create: `src/LifePuzzle.Domain/Schedule/ScheduleEvent.cs`, `ScheduleOccurrence.cs`, `ScheduleOccurrenceExpander.cs`, `Weekdays.cs`
- Test: `src/LifePuzzle.UnitTests/Domain/ScheduleEventTests.cs`, `ScheduleOccurrenceExpanderTests.cs`

**Interfaces:**
- Produces: `ScheduleEvent.Create(householdId, title, memberId, createdByMemberId, start, end, isAllDay, repeatDays, repeatUntil)`, `Update(title, memberId, start, end, isAllDay, repeatDays, repeatUntil)`, `RepeatDays`, `RepeatDaysMask`; `ScheduleOccurrenceExpander.Expand(ScheduleEvent, DateTime rangeStart, DateTime rangeEnd)`.

- [ ] **Step 1:** Write failing tests for the invariants and the expander (one-off, several weekdays, `repeatUntil`, occurrence overlapping `from`, all-day, DST wall clock).
- [ ] **Step 2:** Implement; run `dotnet test src/LifePuzzle.UnitTests`.
- [ ] **Step 3:** Commit (`docs: spec and plan for schedule events`, `feat(domain): schedule events and occurrence expansion`).

### Task 2: Persistence

**Files:**
- Create: `Infrastructure/Persistence/Configurations/ScheduleEventConfiguration.cs`, `Repositories/ScheduleEventRepository.cs`, `Application/Repositories/IScheduleEventRepository.cs`, migration `AddScheduleEvents`
- Modify: `AppDbContext.cs`, `Infrastructure/DependencyInjection.cs`

- [ ] **Step 1:** Map the entity (columns, FKs cascade/cascade/set null, index `(HouseholdId, Start)`), ignore `RepeatDays`.
- [ ] **Step 2:** `dotnet ef migrations add AddScheduleEvents --project src/LifePuzzle.Infrastructure --startup-project src/LifePuzzle.Api --output-dir Persistence/Migrations`.
- [ ] **Step 3:** Implement the repository, register it. Commit.

### Task 3: Contracts, errors, mapping, rules

**Files:**
- Create: `Contracts/Schedule/*`, `Application/Common/Errors/ScheduleEventErrors.cs`, `Common/ScheduleEventKey.cs`, `Common/ScheduleEventRules.cs`, `Mapping/ScheduleEventMapping.cs`
- Test: `UnitTests/Application/Common/ScheduleEventRulesTests.cs`

- [ ] **Step 1:** Request/response DTOs with DataAnnotations; errors; mapping.
- [ ] **Step 2:** `ScheduleEventRules.Validate` with tests for each 400 rule. Commit.

### Task 4: Services and queries

**Files:**
- Create: `Application/Services/{Create,Update,Delete}ScheduleEvent/*`, `Application/Queries/GetScheduleEventById/*`, `GetScheduleEvents/*`
- Modify: `Application/DependencyInjection.cs`
- Test: `UnitTests/Application/Services/*ScheduleEvent*Tests.cs`, `UnitTests/Application/Queries/GetScheduleEventsQueryTests.cs`

- [ ] **Step 1:** Services (member check, caller lookup, `createdByMemberId` kept on update), queries (range validation, expand, sort, page).
- [ ] **Step 2:** Unit tests with mocked repositories. Commit.

### Task 5: Endpoints

**Files:**
- Create: `Api/Endpoints/Schedule/ScheduleEventEndpoints.cs`

- [ ] **Step 1:** Five routes under `api/households/{householdId:guid}/schedule-events`; `Guid[]? memberId`, required `from`/`to`. Commit.

### Task 6: Integration tests, docs

**Files:**
- Create: `IntegrationTests/Schedule/ScheduleEventsEndpointsTests.cs`
- Modify: `IntegrationTests/Platform/OpenApiContractTests.cs`, `IntegrationTests/ApiClientExtensions.cs`, `README.md`, `Api/LifePuzzle.Api.http`

- [ ] **Step 1:** Integration tests: success paths, every 400 rule, 404s, `Z`/offset, member filter, paging, access, member/household deletion; OpenAPI schemas.
- [ ] **Step 2:** README (Domain, Endpoints, access table) and `.http` examples.
- [ ] **Step 3:** `dotnet test src/LifePuzzle.UnitTests` and `dotnet test src/LifePuzzle.IntegrationTests`. Commit.
