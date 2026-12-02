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

- **Households** are the isolation unit (a future auth service will own membership); everything lives under `/api/households/{householdId}`.
- **Members** belong to a household.
- **Months** (one per year/month per household) hold a food budget and their own list of participants, so later membership changes don't rewrite past months.
- **Incomes** and **expenses** are individual entries per participant within a month.
- **Settlement** (computed on every read, never stored): each participant pays `foodBudget / participants` into the joint food account; `leftOver = incomes − expenses − foodShare`; transfers bring every participant to the average left-over amount (greedy, at most `n − 1` transfers, rounded to cents).

## Endpoints

All collection `GET`s are paginated (`page`, `pageSize`). Errors are RFC 9457 Problem Details. Swagger UI documents the full contract.

| Method & path | Purpose |
|---|---|
| `GET/POST /api/households` | list / create household |
| `GET/PUT/DELETE /api/households/{householdId}` | read / rename / delete (cascades everything) |
| `GET/POST /api/households/{householdId}/members` | list / add member |
| `GET/PUT/DELETE /api/households/{householdId}/members/{memberId}` | read / rename / remove (409 if the member is in a month) |
| `GET/POST /api/households/{householdId}/months` | list (newest first) / create (`year`, `month`, `foodBudget`, optional `participantIds` — defaults to all members) |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}` | detail with incomes, expenses and settlement / replace `foodBudget` + `participantIds` / delete |
| `GET /api/households/{householdId}/months/{monthId}/settlement` | settlement only |
| `GET/POST /api/households/{householdId}/months/{monthId}/incomes` | list / add income |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}/incomes/{incomeId}` | read / replace / delete income |
| `GET/POST /api/households/{householdId}/months/{monthId}/expenses` | list / add expense |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}/expenses/{expenseId}` | read / replace / delete expense |

Try them with `src/LifePuzzle.Api/LifePuzzle.Api.http`.

## Running locally

Requires the .NET 10 SDK and a PostgreSQL instance.

```bash
export ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=life_puzzle;Username=postgres;Password=postgres"
dotnet run --project src/LifePuzzle.Api
```

In the Development environment, pending EF Core migrations are applied automatically on startup, and Swagger UI is available at `/swagger`.

## Running with Docker

```bash
docker compose up --build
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
dotnet test tests/LifePuzzle.UnitTests
dotnet test tests/LifePuzzle.IntegrationTests   # requires Docker (Testcontainers spins up real PostgreSQL)
```
