# Life Puzzle — Household Budget API — Design

Date: 2026-12-02
Status: Draft, awaiting approval

## Intent

A household budgeting service. Members of a household record, per month, their individual incomes and expenses (one entry at a time) plus a shared food budget. The service calculates the transfers between members so that everyone ends the month with the same amount left on their account after all expenses and their share of the food budget are paid. Data is stored per month.

It starts as a private tool for the owner and their wife, but a separate authorization service is planned: users will log in, create households and invite friends. The household is the isolation boundary (in place of tenants), so this service is household-scoped from day one.

## Goals

- CRUD over households, household members, months, incomes and expenses through a REST minimal API.
- A per-month settlement: each member's left-over amount and the list of transfers that equalizes them.
- Support households with any number of members (≥ 1), not only two.
- Built exactly like TemplateProject (`C:\Users\dewen\projects\TemplateProject`), which is the structural source of truth.

## Non-goals (for now)

- Authentication / authorization. No users, logins, invitations or membership checks.
- Multiple currencies. Amounts are plain decimals in one implied currency.
- A frontend.
- Recurring entries, categories, budgets other than food, reports across months.

## Anti-goals

- Household scoping that would need a data migration or query rewrite when auth arrives. Every household-owned row carries (directly or via its parent) the household id, and every query filters by it.
- A stored settlement that can drift from the entries. The settlement is always computed from current data.

## Constraints

- .NET 10, C# latest, nullable, warnings as errors — as in TemplateProject.
- PostgreSQL via EF Core (Npgsql), migrations in Infrastructure, auto-migrate in Development.
- Docker: `Dockerfile` + `docker-compose.yml` (api + postgres) like the template.
- Tests: xUnit + Moq unit tests (Domain, Application), xUnit + `WebApplicationFactory` + Testcontainers integration tests.
- No hardcoded secrets beyond the template's local-dev defaults in `appsettings`/compose.

## Approaches considered

| | Approach | Trade-off | Decision |
|---|---|---|---|
| A | **Month as a resource with entries nested under it**, settlement computed on read | Mirrors how the users think (in months); food budget has a natural home; settlement never stale | **Chosen** (nested under households, see below) |
| B | One flat `/entries` resource with type + month fields, separate settlement endpoint | Fewer endpoints, but "month" isn't a real resource and the food budget has nowhere to live | Rejected |
| C | Like A, but settlement persisted and recalculated on every change | Gives history / freezing, but more moving parts and a stale-data risk | Rejected; revisit only if "lock a settled month" becomes a need |

Household scoping was added after the owner described the planned auth service: approach A nested under `/api/households/{householdId}`.

## Decided by the owner

- Incomes and expenses are added **one entry at a time**, each belonging to a member.
- The **food budget** is one amount per month, paid into a **separate joint food account**: each participating member transfers `FoodBudget / participantCount` to it from their own account.
- "Household" is the term for the isolation unit (not "family" or "tenant").
- **Multiple members** per household are supported.
- Data is grouped and stored **per month**.
- Households replace tenants as the isolation unit; auth comes later in a separate service.

## Solution structure (follows TemplateProject)

Solution `LifePuzzle.slnx`:

- `src/LifePuzzle.Domain` — entities and invariants, no dependencies. Includes the settlement calculation (pure logic).
- `src/LifePuzzle.Contracts` — request/response DTOs with DataAnnotations.
- `src/LifePuzzle.Application` — one query (GET) or service (POST/PUT/DELETE) per endpoint under `Queries/` and `Services/`; repository interfaces under `Repositories/`; `Result<T>` + `Error` as in the template.
- `src/LifePuzzle.Infrastructure` — `AppDbContext`, `IEntityTypeConfiguration<T>` per entity, repositories, migrations, auditable stamping.
- `src/LifePuzzle.Api` — one `IEndpoint` class per resource group, `ResultExtensions.ToProblem()`, Swagger, `AddValidation()`, `AddProblemDetails()`.
- `tests/LifePuzzle.UnitTests`, `tests/LifePuzzle.IntegrationTests`.

Copy the template's common types (`Entity`, `AuditableEntity`, `DomainException`, `Result`, `Error`, `ErrorType`, `IQuery`, `IService`, `PagedRequest`, `PagedResponse`, `IEndpoint`, `EndpointExtensions`, `ResultExtensions`) and infrastructure (Dockerfile, compose, `.config/dotnet-tools.json`, `.gitignore`, `.dockerignore`) with the namespace renamed. The Products example is not carried over.

URI convention follows the template: unversioned `api/...` (the template has no versioning).

## Domain model

All entities derive from `AuditableEntity` (Guid id, CreatedAtUtc, UpdatedAtUtc).

- **Household** — `Name` (required, ≤ 200).
- **Member** — `HouseholdId`, `Name` (required, ≤ 200). Later linkable to an auth user; no field for that now (YAGNI).
- **Month** — `HouseholdId`, `Year` (2000–2100), `MonthNumber` (1–12), `FoodBudget` (≥ 0), `Participants` (set of member ids, ≥ 1, all from the same household; join table `MonthParticipant`). Unique on (`HouseholdId`, `Year`, `MonthNumber`).
- **Income** — `MonthId`, `MemberId`, `Description` (required, ≤ 200), `Amount` (> 0).
- **Expense** — `MonthId`, `MemberId`, `Description` (required, ≤ 200), `Amount` (> 0).

**Participants (my call, not yet confirmed by the owner):** a month keeps its own participant list so that members joining or leaving later don't rewrite past months. On create it defaults to all current household members; it can be set explicitly on create and replaced on update. Removing a participant who has entries in that month → 409.

An entry's member must be a participant of its month (enforced in Application, 400 validation problem on violation — the template has no 422 mapping; builder's call).

Money: `decimal`, stored as `numeric(18,2)`.

## Settlement calculation (Domain)

Given a month's members, their incomes and expenses, and the food budget:

Only the month's participants take part.

1. `foodShare = FoodBudget / participantCount` — the amount each participant transfers to the joint food account.
2. For each member: `leftOver = sum(incomes) − sum(expenses) − foodShare`.
3. `target = average(leftOver)`.
4. `balance = leftOver − target` (positive → owes money, negative → is owed).
5. Transfers: greedily match the largest positive balance with the largest negative balance, transfer `min(|a|, |b|)`, repeat until all balances are settled. Produces at most `n − 1` transfers. For two members this is a single transfer of half the difference.
6. Amounts rounded to 2 decimals (`MidpointRounding.ToEven` or AwayFromZero — builder's choice, but consistent); a residual of at most a cent per member is acceptable and not redistributed.

Note: because every participant pays the same food share into the joint account, it lowers everyone's left-over amount equally and does **not** change the member-to-member transfers; it is reported per member as their food-account transfer.

Pure, deterministic, fully unit tested: 1 member (no transfers), 2 members, 3+ members, all-equal (no transfers), zero food budget, members with no entries, rounding.

## REST API

Base: `/api/households`. All collection GETs are paginated (`page`, `pageSize`, `PagedResponse<T>`). Status codes per template: 200, 201 + Location, 204, 400 (validation), 404, 409.

| Method & path | Purpose |
|---|---|
| `GET/POST /api/households` | list / create household |
| `GET/PUT/DELETE /api/households/{householdId}` | read / replace / delete household |
| `GET/POST /api/households/{householdId}/members` | list / add member |
| `GET/PUT/DELETE /api/households/{householdId}/members/{memberId}` | read / rename / remove member |
| `GET/POST /api/households/{householdId}/months` | list months (newest first) / create month (year, month, foodBudget, optional participantIds — defaults to all current members) |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}` | month detail incl. participants, incomes, expenses and settlement / replace food budget and participantIds / delete month with its entries |
| `GET/POST /api/households/{householdId}/months/{monthId}/incomes` | list / add income |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}/incomes/{incomeId}` | read / replace / delete income |
| `GET/POST /api/households/{householdId}/months/{monthId}/expenses` | list / add expense |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}/expenses/{expenseId}` | read / replace / delete expense |
| `GET /api/households/{householdId}/months/{monthId}/settlement` | settlement only |

Rules:

- Every nested lookup filters by its parent ids; a child under the wrong parent is a 404 (this is the future auth seam).
- Creating a duplicate month for a household → 409.
- Deleting a member who participates in any month → 409.
- Deleting a household cascades to members, months and entries.
- An entry referencing a member who is not a participant of the month → 400 validation problem.
- Participant ids not in the household, or an empty participant list → 400 validation problem.

Month detail response (sketch):

```json
{
  "id": "…", "year": 2026, "month": 12, "foodBudget": 8000.00, "participantIds": ["…", "…"],
  "incomes":  [{ "id": "…", "memberId": "…", "description": "Salary", "amount": 35000.00 }],
  "expenses": [{ "id": "…", "memberId": "…", "description": "Rent", "amount": 12000.00 }],
  "settlement": {
    "foodSharePerMember": 4000.00,
    "members": [{ "memberId": "…", "name": "…", "totalIncome": 0, "totalExpenses": 0,
                  "foodAccountTransfer": 0, "leftOver": 0, "leftOverAfterTransfers": 0 }],
    "transfers": [{ "fromMemberId": "…", "toMemberId": "…", "amount": 0 }]
  }
}
```

## Testing

- Unit: domain invariants per entity; settlement calculation (cases above); each query/service with mocked repositories.
- Integration (Testcontainers Postgres): CRUD happy paths per resource, 404 on cross-household access, 409 on duplicate month, on deleting a member who participates in a month, and on removing a participant with entries; a member added after a month exists does not change that month's settlement; month detail returns the expected settlement for a 2-member and a 3-member household.

## Left to the builder

- Whether Income and Expense share a base type / generic services to avoid duplicated knowledge, or stay separate (they are separate REST resources either way).
- Repository granularity (per aggregate vs per entity).
- Exact rounding mode (must be consistent and tested).
- Naming of DTOs and endpoint classes, following the template's style.
