# Life Puzzle Household Budget API Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A .NET 10 minimal API where household members record monthly incomes, expenses and a food budget, and get the transfers that leave every participant with the same left-over amount.

**Architecture:** A copy of TemplateProject (Clean Architecture: Domain, Contracts, Application, Infrastructure, Api), with the Products example removed. Everything sits under `/api/households/{householdId}`. A month owns its participants. Incomes and expenses are one `MonthEntry` entity with an `EntryKind`, exposed as two REST resources. The settlement is a pure Domain calculation, run on every read.

**Tech Stack:** .NET 10, ASP.NET Core minimal APIs, EF Core 10 + Npgsql (PostgreSQL 16), Swashbuckle, xUnit + Moq, WebApplicationFactory + Testcontainers.PostgreSql. Package versions are exactly as in TemplateProject.

**Spec:** `docs/superpowers/specs/2026-12-02-life-puzzle-budget-api-design.md`

**Template (source of truth for structure and style):** `/mnt/c/Users/dewen/projects/TemplateProject`. When a step says "as the template's X", open X and mirror it.

## Global Constraints

- Namespace/solution root: `LifePuzzle`; solution file `LifePuzzle.slnx`; database name `life_puzzle` (tests: `life_puzzle_tests`).
- Target `net10.0`, `Nullable` enable, `ImplicitUsings` enable, plus `TreatWarningsAsErrors` true for all projects (via `Directory.Build.props`).
- No new NuGet packages beyond the template's.
- URIs are unversioned `api/...`, plural, kebab-case, as in the template.
- Every collection GET is paginated with `page`/`pageSize` → `PagedResponse<T>` (template's `PagedRequest` normalization).
- Money is `decimal`, `HasPrecision(18, 2)`. Name/description max length is 200. Year range is 2000–2100. Month is 1–12. Food budget ≥ 0. Entry amount > 0.
- Application returns `Result<T>`. Api maps failures with `ResultExtensions.ToProblem()`. There is one query/service class + interface per endpoint, registered in `AddApplication()`.
- Every lookup of a child filters by all of its parent ids. A child under the wrong parent is `404`.
- `CancellationToken` is passed end-to-end. Reads use `AsNoTracking()` unless the entity will be modified.
- Commit after every task, with message trailer `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **Creating a month in a household with no members**, or with `participantIds: []` → `400` problem `Month.InvalidParticipants`, never a 500. *(Task 6 tests)*
2. **Duplicate ids in `participantIds`** → deduplicated silently, no primary-key violation. *(Task 2 domain test + Task 6 integration test)*
3. **Deleting a household that has members, months and entries** → `204`. FKs from participants/entries to `Members` are `NO ACTION` (not `RESTRICT`), so Postgres cascades through first. *(Task 5 integration test, extended in Task 7)*
4. **Three-way split with thirds** → transfers rounded to cents, no `0.00` transfers, a 1-cent residual tolerated. *(Task 3 test)*
5. **PUT an entry that moves it to a member who is not a participant**, or an entry id that belongs to another month → `400` / `404` respectively. *(Task 7 tests)*

---

## File Structure

```
LifePuzzle.slnx, Directory.Build.props, Dockerfile, docker-compose.yml, .dockerignore, .gitignore, .config/dotnet-tools.json, README.md
src/LifePuzzle.Domain/
  Common/{Entity,AuditableEntity}.cs, Exceptions/DomainException.cs          (copied)
  Households/Household.cs
  Members/Member.cs
  Months/{Month,MonthParticipant}.cs
  Entries/{MonthEntry,EntryKind}.cs
  Settlements/{SettlementCalculator,ParticipantLedger,Settlement,MemberSettlement,Transfer}.cs
src/LifePuzzle.Contracts/
  Common/PagedResponse.cs                                                   (copied)
  Households/, Members/, Months/, Entries/, Settlements/                    (request/response DTOs)
src/LifePuzzle.Application/
  Common/...                                                                (copied: IQuery, IService, PagedRequest, Result, Unit, Errors/)
  Repositories/{IHouseholdRepository,IMemberRepository,IMonthRepository,IMonthEntryRepository}.cs
  Mapping/{HouseholdMapping,MemberMapping,MonthMapping,MonthEntryMapping,SettlementMapping}.cs   (static entity→DTO)
  Queries/<UseCase>/{I<UseCase>Query,<UseCase>Query}.cs
  Services/<UseCase>/{I<UseCase>Service,<UseCase>Service,<UseCase>Command}.cs
  DependencyInjection.cs
src/LifePuzzle.Infrastructure/
  Persistence/AppDbContext.cs                                               (copied, DbSets replaced)
  Persistence/Configurations/{Household,Member,Month,MonthEntry}Configuration.cs
  Persistence/Repositories/{Household,Member,Month,MonthEntry}Repository.cs
  Persistence/Migrations/<ts>_InitialCreate.cs
  DependencyInjection.cs
src/LifePuzzle.Api/
  Program.cs, Endpoints/{IEndpoint,EndpointExtensions}.cs, Extensions/ResultExtensions.cs   (copied)
  Endpoints/{Households/HouseholdEndpoints,Members/MemberEndpoints,Months/MonthEndpoints,Entries/MonthEntryEndpoints}.cs
  LifePuzzle.Api.http
tests/LifePuzzle.UnitTests/{Domain,Application}/...
tests/LifePuzzle.IntegrationTests/{IntegrationTestWebAppFactory,ApiClientExtensions}.cs + one *EndpointsTests.cs per resource
```

`Mapping/` is the one place each entity→response conversion lives. Every query and service that returns that DTO reuses it, which keeps it DRY (the template inlines it, because it only has one resource).

---

### Task 1: Scaffold the solution from TemplateProject

**Files:**
- Create: everything above that is marked "(copied)", plus the solution, project files, Docker files, `.config`, `.gitignore`, `.dockerignore`, `Directory.Build.props`
- Do not copy: anything under `Products/`, the `Migrations/` folder, Products tests, the template's `.git`, `bin`, `obj`

**Interfaces:**
- Produces: compiling empty solution; `AppDbContext` with no DbSets; `AddApplication()`/`AddInfrastructure()` with no registrations except `TimeProvider` + `DbContext`; `IntegrationTestWebAppFactory` (container db `life_puzzle_tests`)

- [ ] **Step 1: Copy and rename.** Use `rsync -a --exclude .git --exclude bin --exclude obj` from the template into the repo root. Then rename every path segment and file content `TemplateProject` → `LifePuzzle` and `template_project` → `life_puzzle` (including the compose volume `life-puzzle-db-data` and the image name in the README). Delete the Products files and the migrations listed above. Remove the Products lines from both `DependencyInjection.cs` files and the `Products` DbSet. Replace the `.http` file contents with a single `GET {{host}}/api/households` request.
- [ ] **Step 2: Add `Directory.Build.props`** at the repo root, with `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
- [ ] **Step 3: Rewrite `README.md`.** Keep the template's sections (projects, conventions, running, Docker, migrations, tests) with the LifePuzzle names. Replace the Products paragraph with one paragraph on the household/month/entry resources and the settlement rule from the spec.
- [ ] **Step 4: Verify.** Run `dotnet build LifePuzzle.slnx` → `Build succeeded. 0 Warning(s) 0 Error(s)`. Then run `grep -ri "templateproject\|template_project\|product" --exclude-dir={bin,obj,.git} .` → no matches, except the word "product" if it appears in prose.
- [ ] **Step 5: Commit** with `chore: scaffold LifePuzzle solution from TemplateProject`.

---

### Task 2: Domain entities

**Files:**
- Create: `src/LifePuzzle.Domain/Households/Household.cs`, `Members/Member.cs`, `Months/Month.cs`, `Months/MonthParticipant.cs`, `Entries/MonthEntry.cs`, `Entries/EntryKind.cs`
- Test: `tests/LifePuzzle.UnitTests/Domain/{HouseholdTests,MemberTests,MonthTests,MonthEntryTests}.cs`

**Interfaces** (all entities follow the template's `Product` shape: `sealed : AuditableEntity`, private ctors, static `Create`, a private parameterless ctor for EF, `const` limits, `DomainException` on invariant violation, trimmed strings):
- `Household`: `const int MaxNameLength = 200`, `string Name`, `static Household Create(string name)`, `void Rename(string name)`
- `Member`: `const int MaxNameLength = 200`, `Guid HouseholdId`, `string Name`, `static Member Create(Guid householdId, string name)`, `void Rename(string name)`
- `MonthParticipant`: `sealed class`, `Guid MemberId { get; private set; }`, ctor `MonthParticipant(Guid memberId)` + a private EF ctor
- `Month`: `const int MinYear = 2000, MaxYear = 2100`; `Guid HouseholdId`, `int Year`, `int MonthNumber`, `decimal FoodBudget`, `IReadOnlyCollection<MonthParticipant> Participants` (backed by `private readonly List<MonthParticipant> _participants`), `IReadOnlyCollection<Guid> ParticipantIds` (derived, not mapped);
  `static Month Create(Guid householdId, int year, int monthNumber, decimal foodBudget, IEnumerable<Guid> participantIds)`, `void Update(decimal foodBudget, IEnumerable<Guid> participantIds)`
- `EntryKind`: `enum { Income = 1, Expense = 2 }`
- `MonthEntry`: `const int MaxDescriptionLength = 200`; `Guid MonthId`, `Guid MemberId`, `EntryKind Kind`, `string Description`, `decimal Amount`;
  `static MonthEntry Create(Guid monthId, EntryKind kind, Guid memberId, string description, decimal amount)`, `void Update(Guid memberId, string description, decimal amount)`

- [ ] **Step 1: Write failing tests.** Use `Method_Scenario_ExpectedResult` names and Arrange/Act/Assert, as in the template's `ProductTests`:

| Test | Assertion |
|---|---|
| `Household.Create_WithBlankName_Throws` / `Member.Create_WithBlankName_Throws` | `Assert.Throws<DomainException>` for `"  "` and for a 201-char name |
| `Member.Create_TrimsName` | `" Anna "` → `"Anna"` |
| `Month.Create_WithValidInput_SetsFields` | year 2026, month 12, food 8000m, 2 ids → `ParticipantIds` equals both ids |
| `Month.Create_WithDuplicateParticipantIds_Deduplicates` | `[a, a, b]` → `ParticipantIds.Count == 2` |
| `Month.Create_WithNoParticipants_Throws` | empty list → `DomainException` |
| `Month.Create_WithOutOfRangeValues_Throws` (Theory) | year 1999 / 2101, month 0 / 13, food −1m → `DomainException` |
| `Month.Update_ReplacesFoodBudgetAndParticipants` | after `Update(5000m, [c])`: `FoodBudget == 5000m`, `ParticipantIds` is `[c]` |
| `MonthEntry.Create_WithNonPositiveAmount_Throws` (Theory) | 0m, −1m → `DomainException` |
| `MonthEntry.Create_WithBlankDescription_Throws` | `""` → `DomainException` |
| `MonthEntry.Update_ChangesMemberDescriptionAndAmount` | fields updated, `Kind` and `MonthId` unchanged |

- [ ] **Step 2: Run** `dotnet test tests/LifePuzzle.UnitTests` → FAIL (types missing).
- [ ] **Step 3: Implement** the entities with the interfaces above. `Month.Update` must clear and re-add `_participants`, so EF sees removals and inserts.
- [ ] **Step 4: Run** `dotnet test tests/LifePuzzle.UnitTests` → all pass.
- [ ] **Step 5: Commit** with `feat(domain): add household, member, month and entry entities`.

---

### Task 3: Settlement calculator

**Files:**
- Create: `src/LifePuzzle.Domain/Settlements/{ParticipantLedger,MemberSettlement,Transfer,Settlement,SettlementCalculator}.cs`
- Test: `tests/LifePuzzle.UnitTests/Domain/SettlementCalculatorTests.cs`

**Interfaces:**
- `public sealed record ParticipantLedger(Guid MemberId, decimal TotalIncome, decimal TotalExpenses);`
- `public sealed record MemberSettlement(Guid MemberId, decimal TotalIncome, decimal TotalExpenses, decimal FoodAccountTransfer, decimal LeftOver, decimal LeftOverAfterTransfers);`
- `public sealed record Transfer(Guid FromMemberId, Guid ToMemberId, decimal Amount);`
- `public sealed record Settlement(decimal FoodSharePerMember, IReadOnlyList<MemberSettlement> Members, IReadOnlyList<Transfer> Transfers);`
- `public static class SettlementCalculator { public static Settlement Calculate(decimal foodBudget, IReadOnlyList<ParticipantLedger> participants); }`. It is pure and stateless. `Members` keeps the input order.

- [ ] **Step 1: Write failing tests.** A, B and C are fixed Guids:

| Test | Input | Expected |
|---|---|---|
| `Calculate_TwoMembers_SingleTransferOfHalfTheDifference` | food 8000; A 30000/0, B 20000/0 | FoodShare 4000; LeftOver A 26000, B 16000; Transfers `[A→B 5000]`; LeftOverAfterTransfers 21000 each |
| `Calculate_FoodBudgetDoesNotChangeTransfers` | same as above, food 0 | Transfers `[A→B 5000]` |
| `Calculate_ThreeMembers_RoundsToCentsAndSettlesInTwoTransfers` | food 0; A 40000/4000, B 25000/0, C 10000/0 | Transfers `[A→C 12333.33, B→C 1333.33]`; LeftOverAfterTransfers A 23666.67, B 23666.67, C 23666.66 |
| `Calculate_FoodShareIsRoundedForThirds` | food 1000; A, B, C all 0/0 | FoodSharePerMember 333.33; Transfers empty |
| `Calculate_AllEqual_NoTransfers` | food 500; A 100/50, B 100/50 | Transfers empty |
| `Calculate_SingleMember_NoTransfers` | food 300; A 1000/200 | LeftOver 500; Transfers empty |
| `Calculate_MemberWithNoEntries_ReceivesTransfer` | food 0; A 1000/0, B 0/0 | `[A→B 500]` |
| `Calculate_NoParticipants_Throws` | empty list | `DomainException` |
| `Calculate_NeverEmitsZeroTransfers` | the three-member case | `Assert.All(transfers, t => Assert.True(t.Amount > 0m))` |

- [ ] **Step 2: Run** `dotnet test tests/LifePuzzle.UnitTests --filter SettlementCalculatorTests` → FAIL.
- [ ] **Step 3: Implement `Calculate`.** Calculate with exact `decimal` values and round only the outputs (`Math.Round(x, 2, MidpointRounding.AwayFromZero)`):

```
foodShare = foodBudget / n
leftOver_i = income_i − expenses_i − foodShare           (exact)
target    = Σ leftOver / n
balance_i = leftOver_i − target                          (>0 pays, <0 receives)
loop:
  payer    = max balance (ties: lowest MemberId)
  receiver = min balance (ties: lowest MemberId)
  if payer.balance < 0.005m or receiver.balance > −0.005m: stop
  amount = min(payer.balance, −receiver.balance)
  emit Transfer(payer, receiver, Round(amount)); payer.balance −= amount; receiver.balance += amount
LeftOverAfterTransfers_i = Round(leftOver_i) − Σ rounded sent + Σ rounded received
```

- [ ] **Step 4: Run** the same filter → all pass.
- [ ] **Step 5: Commit** with `feat(domain): add settlement calculator`.

---

### Task 4: Persistence (DbContext, configurations, repositories, migration)

**Files:**
- Create: `src/LifePuzzle.Application/Repositories/*.cs`, `src/LifePuzzle.Infrastructure/Persistence/Configurations/*.cs`, `Persistence/Repositories/*.cs`, `Persistence/Migrations/*_InitialCreate*.cs`
- Modify: `AppDbContext.cs` (DbSets `Households`, `Members`, `Months`, `MonthEntries`), `Infrastructure/DependencyInjection.cs` (register 4 repositories, scoped)

**Interfaces** (Application/Repositories; every method takes a `CancellationToken` last; paged methods return `(IReadOnlyList<T> Items, int TotalCount)`; every repository has `Add`, `Remove`, `Task SaveChangesAsync(CancellationToken)`, as in the template):
- `IHouseholdRepository`: `GetByIdAsync(Guid id)`, `ExistsAsync(Guid id)`, `GetPagedAsync(int skip, int take)` (ordered by `CreatedAtUtc`)
- `IMemberRepository`: `GetAsync(Guid householdId, Guid memberId)`, `GetPagedAsync(Guid householdId, int skip, int take)` (by `CreatedAtUtc`), `GetIdsAsync(Guid householdId) → IReadOnlyList<Guid>`, `GetNamesAsync(IReadOnlyCollection<Guid> memberIds) → IReadOnlyDictionary<Guid,string>`, `IsParticipantInAnyMonthAsync(Guid memberId) → bool`
- `IMonthRepository`: `GetAsync(Guid householdId, Guid monthId)` (includes `Participants`, tracked), `ExistsAsync(Guid householdId, int year, int monthNumber)`, `GetPagedAsync(Guid householdId, int skip, int take)` (newest first: `Year` desc, `MonthNumber` desc; includes `Participants`)
- `IMonthEntryRepository`: `GetAsync(Guid monthId, EntryKind kind, Guid entryId)`, `GetPagedAsync(Guid monthId, EntryKind kind, int skip, int take)` (by `CreatedAtUtc`), `GetByMonthAsync(Guid monthId) → IReadOnlyList<MonthEntry>` (both kinds, no tracking), `GetMemberIdsWithEntriesAsync(Guid monthId) → IReadOnlySet<Guid>`

EF model (one `IEntityTypeConfiguration<T>` each, mirroring the template's `ProductConfiguration`):
- Tables: `Households`, `Members`, `Months`, `MonthParticipants`, `MonthEntries`.
- `Member.HouseholdId` → `Household` **Cascade**. `Month.HouseholdId` → `Household` **Cascade**. Unique index on (`HouseholdId`, `Year`, `MonthNumber`).
- `Participants` is an `OwnsMany`. Table `MonthParticipants`, key (`MonthId`, `MemberId`), owner cascade. FK `MemberId` → `Member` is **`DeleteBehavior.NoAction`**. Ignore `ParticipantIds`. Use field access for `_participants`.
- `MonthEntry.MonthId` → `Month` **Cascade**. `MemberId` → `Member` is **NoAction**. `Kind` is stored as a string (`HasConversion<string>()`, max length 20). Index on (`MonthId`, `Kind`).
- All money uses `HasPrecision(18, 2)`.

- [ ] **Step 1: Implement** the interfaces, configurations and repositories. `GetNamesAsync`, `GetIdsAsync`, `GetByMonthAsync` and the paged reads use `AsNoTracking()`. `GetAsync` methods stay tracked, because services mutate through them.
- [ ] **Step 2: Generate the migration** with `dotnet tool restore && dotnet ef migrations add InitialCreate --project src/LifePuzzle.Infrastructure --startup-project src/LifePuzzle.Api --output-dir Persistence/Migrations`. Then inspect it: all FKs to `Members` from `MonthParticipants`/`MonthEntries` must show `onDelete: ReferentialAction.NoAction`.
- [ ] **Step 3: Verify** with `dotnet build LifePuzzle.slnx` → 0 warnings, 0 errors. Behaviour is exercised by the integration tests in Tasks 5–7.
- [ ] **Step 4: Commit** with `feat(infrastructure): add persistence model, repositories and initial migration`.

---

### Task 5: Households and members endpoints

**Files:**
- Create: Contracts `Households/{CreateHouseholdRequest,UpdateHouseholdRequest,HouseholdResponse}.cs`, `Members/{CreateMemberRequest,UpdateMemberRequest,MemberResponse}.cs`; Application `Mapping/{HouseholdMapping,MemberMapping}.cs`, the use cases below; Api `Endpoints/Households/HouseholdEndpoints.cs`, `Endpoints/Members/MemberEndpoints.cs`
- Modify: `Application/DependencyInjection.cs`
- Test: `tests/LifePuzzle.UnitTests/Application/Services/DeleteMemberServiceTests.cs`, `tests/LifePuzzle.IntegrationTests/ApiClientExtensions.cs`, `Households/HouseholdsEndpointsTests.cs`, `Members/MembersEndpointsTests.cs`

**Interfaces:**
- Requests are classes with DataAnnotations, as in the template's `CreateProductRequest`: `{ [Required, MaxLength(200)] string Name }` for all four.
- `HouseholdResponse(Guid Id, string Name, DateTimeOffset CreatedAtUtc, DateTimeOffset? UpdatedAtUtc)`
- `MemberResponse(Guid Id, Guid HouseholdId, string Name, DateTimeOffset CreatedAtUtc, DateTimeOffset? UpdatedAtUtc)`
- Mapping: `static HouseholdResponse ToResponse(this Household)`, `static MemberResponse ToResponse(this Member)`
- Use cases (interface `I<Name>` : `IQuery`/`IService<TRequest, TResponse>`; commands are records next to their service):

| Endpoint | Class | Request type → Response |
|---|---|---|
| `GET api/households` | `GetHouseholdsQuery` | `PagedRequest` → `PagedResponse<HouseholdResponse>` |
| `GET api/households/{householdId}` (name `GetHouseholdById`) | `GetHouseholdByIdQuery` | `Guid` → `HouseholdResponse` |
| `POST api/households` | `CreateHouseholdService` | `CreateHouseholdRequest` → `HouseholdResponse` (201 at `GetHouseholdById`) |
| `PUT api/households/{householdId}` | `UpdateHouseholdService` | `UpdateHouseholdCommand(Guid HouseholdId, UpdateHouseholdRequest Body)` → `HouseholdResponse` |
| `DELETE api/households/{householdId}` | `DeleteHouseholdService` | `Guid` → `Unit` (204) |
| `GET …/{householdId}/members` | `GetMembersQuery` | `GetMembersRequest(Guid HouseholdId, PagedRequest Paging)` → `PagedResponse<MemberResponse>` |
| `GET …/members/{memberId}` (name `GetMemberById`) | `GetMemberByIdQuery` | `MemberKey(Guid HouseholdId, Guid MemberId)` → `MemberResponse` |
| `POST …/members` | `CreateMemberService` | `CreateMemberCommand(Guid HouseholdId, CreateMemberRequest Body)` → `MemberResponse` (201) |
| `PUT …/members/{memberId}` | `UpdateMemberService` | `UpdateMemberCommand(MemberKey Key, UpdateMemberRequest Body)` → `MemberResponse` |
| `DELETE …/members/{memberId}` | `DeleteMemberService` | `MemberKey` → `Unit` (204) |

- Error codes: `Household.NotFound` (404) when a household-scoped call targets a missing household, including list/create members; `Member.NotFound` (404); `Member.InUse` (409) when `IsParticipantInAnyMonthAsync` is true.
- `ApiClientExtensions` (static, on `HttpClient`), used by all later integration tests: `CreateHouseholdAsync(string? name = null) → HouseholdResponse`, `CreateMemberAsync(Guid householdId, string name) → MemberResponse`. Each asserts `201` and deserializes the body.

- [ ] **Step 1: Write failing tests.**
  - Unit `DeleteMemberServiceTests`: `ExecuteAsync_WhenMemberParticipatesInAMonth_ReturnsConflict` (`Error.Code == "Member.InUse"`, `Remove` never called); `ExecuteAsync_WhenMemberMissing_ReturnsNotFound`; `ExecuteAsync_WhenFree_RemovesAndSaves`.
  - Integration `HouseholdsEndpointsTests`: create → `201` + `Location`; get → `200` with the same name; put → `200`, name changed, `UpdatedAtUtc` not null; list → contains the created id; delete → `204`, then get → `404`; create with empty name → `400`; get with a random id → `404`.
  - Integration `MembersEndpointsTests`: create/get/put/delete round trip; **`GetMember_UnderAnotherHousehold_ReturnsNotFound`** (member of H1 requested via H2 → `404`); `CreateMember_ForMissingHousehold_ReturnsNotFound`.
  - Integration `HouseholdsEndpointsTests.DeleteHousehold_WithMembers_ReturnsNoContent`. Task 7 extends it with months and entries (Review Focus 3).
- [ ] **Step 2: Run** `dotnet test tests/LifePuzzle.UnitTests` and `dotnet test tests/LifePuzzle.IntegrationTests` → FAIL.
- [ ] **Step 3: Implement** contracts, mapping, use cases, DI registrations and the two endpoint classes. Mirror the template's `ProductEndpoints` for route-group structure, `.WithName/.Produces/.ProducesProblem/.ProducesValidationProblem` metadata, `WithTags("Households")`/`WithTags("Members")`, and the paging parameters `int page = 1, int pageSize = 20`.
- [ ] **Step 4: Run** both test projects → all pass.
- [ ] **Step 5: Commit** with `feat: add households and members endpoints`.

---

### Task 6: Months endpoints (with participants and settlement)

**Files:**
- Create: Contracts `Months/{CreateMonthRequest,UpdateMonthRequest,MonthResponse,MonthDetailResponse}.cs`, `Settlements/{SettlementResponse,MemberSettlementResponse,TransferResponse}.cs`, `Entries/MonthEntryResponse.cs`; Application `Mapping/{MonthMapping,MonthEntryMapping,SettlementMapping}.cs`, the use cases below; Api `Endpoints/Months/MonthEndpoints.cs`
- Modify: `Application/DependencyInjection.cs`
- Test: `tests/LifePuzzle.UnitTests/Application/Services/{CreateMonthServiceTests,UpdateMonthServiceTests}.cs`, `tests/LifePuzzle.UnitTests/Application/Queries/GetMonthSettlementQueryTests.cs`, `tests/LifePuzzle.IntegrationTests/Months/MonthsEndpointsTests.cs`

**Interfaces:**
- `CreateMonthRequest { [Range(2000, 2100)] int Year; [Range(1, 12)] int Month; [Range(0, double.MaxValue)] decimal FoodBudget; List<Guid>? ParticipantIds }`. `null` means all current members.
- `UpdateMonthRequest { [Range(0, double.MaxValue)] decimal FoodBudget; [Required] List<Guid> ParticipantIds }`
- `MonthResponse(Guid Id, Guid HouseholdId, int Year, int Month, decimal FoodBudget, IReadOnlyList<Guid> ParticipantIds, DateTimeOffset CreatedAtUtc, DateTimeOffset? UpdatedAtUtc)`
- `MonthEntryResponse(Guid Id, Guid MonthId, Guid MemberId, string Description, decimal Amount, DateTimeOffset CreatedAtUtc, DateTimeOffset? UpdatedAtUtc)`
- `MemberSettlementResponse(Guid MemberId, string Name, decimal TotalIncome, decimal TotalExpenses, decimal FoodAccountTransfer, decimal LeftOver, decimal LeftOverAfterTransfers)`; `TransferResponse(Guid FromMemberId, Guid ToMemberId, decimal Amount)`; `SettlementResponse(decimal FoodSharePerMember, IReadOnlyList<MemberSettlementResponse> Members, IReadOnlyList<TransferResponse> Transfers)`
- `MonthDetailResponse(Guid Id, Guid HouseholdId, int Year, int Month, decimal FoodBudget, IReadOnlyList<Guid> ParticipantIds, IReadOnlyList<MonthEntryResponse> Incomes, IReadOnlyList<MonthEntryResponse> Expenses, SettlementResponse Settlement, DateTimeOffset CreatedAtUtc, DateTimeOffset? UpdatedAtUtc)`
- Mapping: `MonthMapping.ToResponse(this Month)`, `MonthEntryMapping.ToResponse(this MonthEntry)`, `SettlementMapping.ToResponse(this Settlement, IReadOnlyDictionary<Guid,string> names)`, and **`SettlementMapping.ToLedgers(Month month, IReadOnlyList<MonthEntry> entries) → IReadOnlyList<ParticipantLedger>`**: one ledger per participant (in participant order), summing that member's entries by `Kind`. This is the one place entries become ledgers.
- `MonthKey(Guid HouseholdId, Guid MonthId)`

| Endpoint | Class | Request → Response |
|---|---|---|
| `GET …/{householdId}/months` | `GetMonthsQuery` | `GetMonthsRequest(Guid HouseholdId, PagedRequest Paging)` → `PagedResponse<MonthResponse>` |
| `GET …/months/{monthId}` (name `GetMonthById`) | `GetMonthByIdQuery` | `MonthKey` → `MonthDetailResponse` |
| `GET …/months/{monthId}/settlement` | `GetMonthSettlementQuery` | `MonthKey` → `SettlementResponse` |
| `POST …/months` | `CreateMonthService` | `CreateMonthCommand(Guid HouseholdId, CreateMonthRequest Body)` → `MonthResponse` (201 at `GetMonthById`) |
| `PUT …/months/{monthId}` | `UpdateMonthService` | `UpdateMonthCommand(MonthKey Key, UpdateMonthRequest Body)` → `MonthResponse` |
| `DELETE …/months/{monthId}` | `DeleteMonthService` | `MonthKey` → `Unit` (204) |

- Rules and error codes:
  - `Household.NotFound` (404). `Month.NotFound` (404). `Month.AlreadyExists` (409) when `ExistsAsync(householdId, year, month)`.
  - `Month.InvalidParticipants` (400, `Error.Validation`) in three cases: the resolved participant list is empty (no members, or `[]`); any id is not in `IMemberRepository.GetIdsAsync(householdId)`; or (update only) `UpdateMonthRequest.ParticipantIds` is empty.
  - `Month.ParticipantHasEntries` (409) on update when a removed participant is in `GetMemberIdsWithEntriesAsync(monthId)`.
- Settlement reads (`GetMonthByIdQuery`, `GetMonthSettlementQuery`): load month → `GetByMonthAsync` → `SettlementCalculator.Calculate(month.FoodBudget, SettlementMapping.ToLedgers(...))` → `GetNamesAsync(month.ParticipantIds)` → map. `Incomes`/`Expenses` in the detail are the month's entries filtered by `Kind`, ordered by `CreatedAtUtc`. A month's entry count is bounded by one household's month, so the detail response embeds them unpaged. The paged lists are on the entry resources in Task 7.

- [ ] **Step 1: Write failing tests.**
  - Unit `CreateMonthServiceTests`: `ExecuteAsync_WithNullParticipants_UsesAllHouseholdMembers`; `ExecuteAsync_WhenHouseholdHasNoMembers_ReturnsInvalidParticipants`; `ExecuteAsync_WithForeignMemberId_ReturnsInvalidParticipants`; `ExecuteAsync_WhenMonthExists_ReturnsConflict` (`Month.AlreadyExists`).
  - Unit `UpdateMonthServiceTests`: `ExecuteAsync_RemovingParticipantWithEntries_ReturnsConflict` (`Month.ParticipantHasEntries`, `SaveChangesAsync` never called); `ExecuteAsync_WithEmptyParticipants_ReturnsInvalidParticipants`; `ExecuteAsync_Valid_UpdatesAndSaves`.
  - Unit `GetMonthSettlementQueryTests.ExecuteAsync_TwoParticipants_ReturnsTransferWithNames`: repositories mocked with A (income 30000), B (income 20000), food 8000 → one transfer A→B 5000, `Members[0].Name == "A"`.
  - Integration `MonthsEndpointsTests`:
    - `CreateMonth_WithoutParticipantIds_IncludesAllMembers`
    - `CreateMonth_Duplicate_ReturnsConflict`
    - `CreateMonth_InHouseholdWithoutMembers_ReturnsBadRequest` (Review Focus 1)
    - `CreateMonth_WithEmptyParticipantIds_ReturnsBadRequest`
    - `CreateMonth_WithDuplicateParticipantIds_ReturnsCreatedWithDistinctIds` (Review Focus 2)
    - `CreateMonth_WithMemberOfAnotherHousehold_ReturnsBadRequest`
    - `GetMonth_UnderAnotherHousehold_ReturnsNotFound`
    - `ListMonths_ReturnsNewestFirst` (create 2026-11 then 2026-12 → first item is 12)
    - `MemberAddedLater_DoesNotChangeExistingMonth` (create month with A, B; add C; GET month → `ParticipantIds` still `[A, B]`, settlement has 2 members)
    - `DeleteMember_WhoParticipatesInMonth_ReturnsConflict`
    - `UpdateMonth_ReplacesFoodBudgetAndParticipants`
    - `DeleteMonth_ReturnsNoContent_ThenNotFound`
- [ ] **Step 2: Run** both test projects → the new tests FAIL.
- [ ] **Step 3: Implement** contracts, mapping, use cases, DI and `MonthEndpoints` (tag `Months`, same metadata pattern as Task 5).
- [ ] **Step 4: Run** both test projects → all pass.
- [ ] **Step 5: Commit** with `feat: add months endpoints with participants and settlement`.

---

### Task 7: Incomes and expenses endpoints

**Files:**
- Create: Contracts `Entries/{CreateMonthEntryRequest,UpdateMonthEntryRequest}.cs`; Application use cases below; Api `Endpoints/Entries/MonthEntryEndpoints.cs`
- Modify: `Application/DependencyInjection.cs`; `tests/LifePuzzle.IntegrationTests/Households/HouseholdsEndpointsTests.cs` (extend the delete test); `ApiClientExtensions.cs` (add `CreateMonthAsync(Guid householdId, int year, int month, decimal foodBudget) → MonthResponse` and `CreateEntryAsync(Guid householdId, Guid monthId, string resource /* "incomes"|"expenses" */, Guid memberId, string description, decimal amount) → MonthEntryResponse`)
- Test: `tests/LifePuzzle.UnitTests/Application/Services/{CreateMonthEntryServiceTests,UpdateMonthEntryServiceTests}.cs`, `tests/LifePuzzle.IntegrationTests/Entries/MonthEntriesEndpointsTests.cs`

**Interfaces:**
- `CreateMonthEntryRequest` and `UpdateMonthEntryRequest`: `{ [Required] Guid MemberId; [Required, MaxLength(200)] string Description; [Range(typeof(decimal), "0.01", "79228162514264337593543950335")] decimal Amount }`
- `MonthEntryScope(Guid HouseholdId, Guid MonthId, EntryKind Kind)`; `MonthEntryKey(MonthEntryScope Scope, Guid EntryId)`
- A single set of kind-parameterized use cases serves both resources:

| Use case | Request → Response |
|---|---|
| `GetMonthEntriesQuery` | `GetMonthEntriesRequest(MonthEntryScope Scope, PagedRequest Paging)` → `PagedResponse<MonthEntryResponse>` |
| `GetMonthEntryByIdQuery` | `MonthEntryKey` → `MonthEntryResponse` |
| `CreateMonthEntryService` | `CreateMonthEntryCommand(MonthEntryScope Scope, CreateMonthEntryRequest Body)` → `MonthEntryResponse` |
| `UpdateMonthEntryService` | `UpdateMonthEntryCommand(MonthEntryKey Key, UpdateMonthEntryRequest Body)` → `MonthEntryResponse` |
| `DeleteMonthEntryService` | `MonthEntryKey` → `Unit` |

- Every use case first loads the month via `IMonthRepository.GetAsync(householdId, monthId)` → `Month.NotFound` (404). A missing entry → `$"{Kind}.NotFound"` (`Income.NotFound`/`Expense.NotFound`, 404). A member who is not in `month.ParticipantIds` → `Entry.MemberNotParticipant` (400, `Error.Validation`).
- `MonthEntryEndpoints` maps **two** route groups from one class: a private `MapGroup(app, string resource, EntryKind kind, string tag)` is called with `("incomes", Income, "Incomes")` and `("expenses", Expense, "Expenses")`. Route names are `GetIncomeById`/`GetExpenseById` (used for the 201 `Location`).

- [ ] **Step 1: Write failing tests.**
  - Unit `CreateMonthEntryServiceTests`: `ExecuteAsync_MemberNotParticipant_ReturnsValidationError`; `ExecuteAsync_MonthMissing_ReturnsNotFound`; `ExecuteAsync_Valid_AddsEntryWithKind` (`Kind == Expense` when the scope says so).
  - Unit `UpdateMonthEntryServiceTests`: `ExecuteAsync_MoveToNonParticipant_ReturnsValidationError` (Review Focus 5); `ExecuteAsync_EntryMissing_ReturnsIncomeNotFound` (code `Income.NotFound`).
  - Integration `MonthEntriesEndpointsTests`:
    - `CreateIncome_ReturnsCreatedWithLocation`, then the same for expenses
    - `ListIncomes_DoesNotIncludeExpenses`
    - `GetExpense_ViaIncomesRoute_ReturnsNotFound`
    - `GetIncome_UnderAnotherMonth_ReturnsNotFound` (Review Focus 5)
    - `UpdateIncome_ToNonParticipant_ReturnsBadRequest`
    - `DeleteExpense_ReturnsNoContent`
    - `CreateIncome_WithZeroAmount_ReturnsBadRequest`
    - `UpdateMonth_RemovingParticipantWithEntries_ReturnsConflict`
    - **`GetMonth_ThreeMembers_ReturnsExpectedSettlement`**: the Task 3 three-member case, through HTTP; assert the two transfers 12333.33 / 1333.33
    - **`GetMonth_TwoMembers_ReturnsExpectedSettlement`**: A income 30000, B income 20000, food 8000 → transfer A→B 5000, `FoodAccountTransfer` 4000 each, `Incomes.Count == 2`
  - Extend `HouseholdsEndpointsTests.DeleteHousehold_WithMembers_ReturnsNoContent` → rename it `DeleteHousehold_WithMembersMonthsAndEntries_ReturnsNoContent` (Review Focus 3).
- [ ] **Step 2: Run** both test projects → the new tests FAIL.
- [ ] **Step 3: Implement** contracts, use cases, DI and `MonthEntryEndpoints`.
- [ ] **Step 4: Run** both test projects → all pass.
- [ ] **Step 5: Commit** with `feat: add incomes and expenses endpoints`.

---

### Task 8: Docs, `.http` file and end-to-end verification

**Files:**
- Modify: `README.md` (endpoint table from the spec's REST API section), `src/LifePuzzle.Api/LifePuzzle.Api.http` (one request per endpoint, using `@householdId`/`@monthId`/`@memberId` variables)

- [ ] **Step 1: Update** the README and `.http` file.
- [ ] **Step 2: Full verification.** `dotnet build LifePuzzle.slnx` → 0 warnings. `dotnet test` (whole solution) → all pass. `docker compose up --build -d`, then `curl -s -o /dev/null -w "%{http_code}" http://localhost:8080/swagger/index.html` → `200`. Then run `docker compose down`.
- [ ] **Step 3: Commit** with `docs: document API and add http requests`.
