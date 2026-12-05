# Caller's Member Id on Households Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every `HouseholdResponse` carries `MemberId`, the caller's own member id in that household.

**Architecture:** Replace the role-only repository lookup with one that returns the caller's membership (member id + role), then thread the member id through `HouseholdMapping.ToResponse` and every query/service that produces a `HouseholdResponse`. Additive contract change; no migration.

**Tech Stack:** .NET 10 minimal API, EF Core + PostgreSQL, xUnit + Moq, WebApplicationFactory + Testcontainers.

**Spec:** `docs/superpowers/specs/2026-12-05-caller-member-id-design.md`

## Global Constraints

- `HouseholdResponse.MemberId` is `Guid`, non-nullable, so the OpenAPI document marks it required (existing `OpenApiContractTests` enforces this).
- No change to existing response fields, routes or status codes. No EF migration.
- Follow README conventions: one query/service per endpoint, `Result<T>`, repositories own all DB access, `AsNoTracking` for reads.
- Work on branch `feature/caller-member-id`; commit the spec with Task 1.

## Review Focus

- A user in two households gets a different `MemberId` for each, both in the list and by id (Task 2 integration test).
- Accepting an invitation tied to an existing unlinked member returns *that* member's id, not a new one (Task 2 integration test).
- Accepting when the caller is already a member returns their existing member id (Task 2 unit test).
- The concurrent-acceptance conflict path returns the member id it re-reads (Task 2 unit test).
- `PUT /api/households/{id}` returns the owner's member id, not `Guid.Empty` (Task 2 integration test).

---

### Task 1: Membership lookup returns member id and role

Behavior-preserving refactor: the household access check keeps working exactly as before.

**Files:**
- Create: `src/LifePuzzle.Application/Common/HouseholdMembership.cs`
- Modify: `src/LifePuzzle.Application/Repositories/IMemberRepository.cs` (replace `GetRoleAsync`)
- Modify: `src/LifePuzzle.Infrastructure/Persistence/Repositories/MemberRepository.cs:38-42`
- Modify: `src/LifePuzzle.Application/Repositories/IHouseholdRepository.cs` (`GetPagedForUserAsync` return type)
- Modify: `src/LifePuzzle.Infrastructure/Persistence/Repositories/HouseholdRepository.cs:26-43`
- Modify: `src/LifePuzzle.Application/Queries/GetHouseholdMembership/GetHouseholdMembershipQuery.cs`
- Modify (callers only, to compile): `GetHouseholdByIdQuery.cs`, `GetHouseholdsQuery.cs`, `AcceptInvitationService.cs` — use `.Role` from the new shape; member id is wired in Task 2
- Test: `src/LifePuzzle.UnitTests/Application/Services/AcceptInvitationServiceTests.cs` (re-point the `GetRoleAsync` mock)

**Interfaces:**
- Produces:
  - `public sealed record HouseholdMembership(Guid MemberId, MemberRole Role);` (namespace `LifePuzzle.Application.Common`)
  - `IMemberRepository.GetMembershipAsync(Guid householdId, string userId, CancellationToken cancellationToken) : Task<HouseholdMembership?>` — null when the user is not a member. `GetRoleAsync` is removed.
  - `IHouseholdRepository.GetPagedForUserAsync(...) : Task<(IReadOnlyList<(Household Household, HouseholdMembership Membership)> Items, int TotalCount)>`

- [ ] **Step 1: Create the branch and commit the spec**

```bash
git checkout -b feature/caller-member-id
git add docs/superpowers/specs/2026-12-05-caller-member-id-design.md docs/superpowers/plans/2026-12-05-caller-member-id.md
git commit -m "docs: spec and plan for caller member id on households"
```

- [ ] **Step 2: Add `HouseholdMembership`, replace `GetRoleAsync` with `GetMembershipAsync`, change `GetPagedForUserAsync`**

EF projection: `.Select(m => new HouseholdMembership(m.Id, m.Role))` with `SingleOrDefaultAsync`; in the household join, `select new { Household = household, MemberId = member.Id, member.Role }`. `GetHouseholdMembershipQuery` returns `membership.Role`. Other callers read `.Role` for now. In `AcceptInvitationServiceTests.ExecuteAsync_ConcurrentAcceptanceAlreadyJoined_ReturnsHousehold`, set up `GetMembershipAsync` to return `new HouseholdMembership(<a member id>, MemberRole.Member)`.

- [ ] **Step 3: Build and run all tests**

Run: `dotnet build && dotnet test`
Expected: build succeeds with no warnings; all tests pass (no behavior change).

- [ ] **Step 4: Commit**

```bash
git commit -am "refactor: member lookup returns the caller's membership (id and role)"
```

---

### Task 2: `MemberId` on `HouseholdResponse`

**Files:**
- Modify: `src/LifePuzzle.Contracts/Households/HouseholdResponse.cs`
- Modify: `src/LifePuzzle.Application/Mapping/HouseholdMapping.cs`
- Modify: `src/LifePuzzle.Application/Queries/GetHouseholds/GetHouseholdsQuery.cs`
- Modify: `src/LifePuzzle.Application/Queries/GetHouseholdById/GetHouseholdByIdQuery.cs`
- Modify: `src/LifePuzzle.Application/Services/CreateHousehold/CreateHouseholdService.cs`
- Modify: `src/LifePuzzle.Application/Services/UpdateHousehold/UpdateHouseholdService.cs`
- Modify: `src/LifePuzzle.Application/Services/AcceptInvitation/AcceptInvitationService.cs`
- Test: `src/LifePuzzle.IntegrationTests/Households/HouseholdsEndpointsTests.cs`
- Test: `src/LifePuzzle.IntegrationTests/Invitations/InvitationsEndpointsTests.cs`
- Test: `src/LifePuzzle.UnitTests/Application/Services/AcceptInvitationServiceTests.cs`
- Test: `src/LifePuzzle.UnitTests/Application/Services/CreateHouseholdServiceTests.cs`

**Interfaces:**
- Consumes: `HouseholdMembership`, `IMemberRepository.GetMembershipAsync`, `GetPagedForUserAsync` (Task 1).
- Produces:
  - `HouseholdResponse(Guid Id, string Name, string Role, Guid MemberId, DateTimeOffset CreatedAtUtc, DateTimeOffset? UpdatedAtUtc)` with `<param name="MemberId">The caller's own member in the household.</param>`
  - `HouseholdMapping.ToResponse(this Household household, HouseholdMembership caller) : HouseholdResponse` (replaces the `MemberRole callerRole` overload)

- [ ] **Step 1: Write the failing integration tests** (in `HouseholdsEndpointsTests`; read the owner via `GET /api/households/{id}/members` → the single item with `Role == "Owner"`)

```csharp
[Fact]
public async Task CreateHousehold_ReturnsOwnersMemberId()
// created.MemberId == owner.Id

[Fact]
public async Task GetHouseholdAndList_ReturnOwnersMemberId()
// GET by id .MemberId == owner.Id; list item with Id == created.Id has .MemberId == owner.Id

[Fact]
public async Task UpdateHousehold_ReturnsOwnersMemberId()
// PUT body .MemberId == owner.Id

[Fact]
public async Task ListHouseholds_TwoHouseholds_ReturnDifferentMemberIds()
// create two households; each list item's MemberId equals that household's owner id; the two differ
```

In `InvitationsEndpointsTests`:

```csharp
// InviteAndAccept_InviteeSeesHouseholdAndCanAddExpense: add
Assert.Equal(me.Id, joined.MemberId);

// Invite_LinkedToExistingMember_KeepsTheirEntries: add — the accepted HouseholdResponse
Assert.Equal(existingMember.Id, accepted.MemberId);
```

- [ ] **Step 2: Write the failing unit tests** (in `AcceptInvitationServiceTests` / `CreateHouseholdServiceTests`)

```csharp
// ExecuteAsync_WithUnlinkedMemberId_LinksThatMember: add
Assert.Equal(member.Id, result.Value.MemberId);
// ExecuteAsync_WithMemberIdLinkedMeanwhile_CreatesNewMember: add
Assert.Equal(added.Id, result.Value.MemberId);
// ExecuteAsync_CallerAlreadyMember_RemovesInvitationOnly: add
Assert.Equal(<existing member>.Id, result.Value.MemberId);
// ExecuteAsync_ConcurrentAcceptanceAlreadyJoined_ReturnsHousehold: add
Assert.Equal(<membership member id from Task 1 setup>, result.Value.MemberId);
// CreateHouseholdServiceTests success case: add
Assert.Equal(<owner member captured from memberRepository.Add>.Id, result.Value.MemberId);
```

- [ ] **Step 3: Run tests to verify they fail**

Run: `dotnet build`
Expected: compile errors on `MemberId` (property not defined).

- [ ] **Step 4: Add `MemberId` to the contract and mapping; thread it through every producer**

- `GetHouseholdsQuery`: `row.Household.ToResponse(row.Membership)`.
- `GetHouseholdByIdQuery`: `GetMembershipAsync`; null → `HouseholdErrors.NotFound`.
- `CreateHouseholdService`: keep the created owner `Member` in a local; `new HouseholdMembership(owner.Id, MemberRole.Owner)`.
- `UpdateHouseholdService`: inject `IMemberRepository` and `ICurrentUser`; after save, `GetMembershipAsync(household.Id, currentUser.UserId)`; null → `HouseholdErrors.NotFound` (the access filter makes this unreachable in practice).
- `AcceptInvitationService`: `JoinAsync` returns the `Member` it linked or added; the result uses `existing ?? joined`; the conflict path uses the `HouseholdMembership` it re-reads.

- [ ] **Step 5: Run all tests**

Run: `dotnet build && dotnet test`
Expected: no warnings; all tests pass, including `OpenApiContractTests.SwaggerDocument_NonNullableProperties_AreRequiredAndNotNullable` (covers `memberId` being required).

- [ ] **Step 6: Update README**

In the Endpoints table row for `GET /api/households`, mention the caller's `role` and `memberId`.

- [ ] **Step 7: Commit**

```bash
git add -A src README.md
git commit -m "feat(api): return the caller's member id on households"
```
