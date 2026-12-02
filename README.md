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
- **Months** (one per year/month per household) hold a food budget and their own list of participants, so later membership changes don't rewrite past months.
- **Incomes** and **expenses** are individual entries per participant within a month.
- **Settlement** (computed on every read, never stored): each participant pays `foodBudget / participants` into the joint food account; `leftOver = incomes − expenses − foodShare`; transfers bring every participant to the average left-over amount (greedy, at most `n − 1` transfers, rounded to cents).

## Endpoints

All collection `GET`s are paginated (`page`, `pageSize`). Errors are RFC 9457 Problem Details. Swagger UI documents the full contract.

| Method & path | Purpose |
|---|---|
| `GET/POST /api/households` | list / create household |
| `GET/PUT/DELETE /api/households/{householdId}` | read / rename / delete (cascades everything) |
| `GET /api/households` | only households the caller is a member of, with the caller's `role` |
| `GET/POST /api/households/{householdId}/members` | list / add member |
| `GET/PUT/DELETE /api/households/{householdId}/members/{memberId}` | read / rename / remove (409 if the member is in a month, or is the owner) |
| `DELETE /api/households/{householdId}/members/{memberId}/user-link` | remove that person's access; the member and their history stay |
| `GET/POST /api/households/{householdId}/months` | list (newest first) / create (`year`, `month`, `foodBudget`, optional `participantIds` — defaults to all members) |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}` | detail with incomes, expenses and settlement / replace `foodBudget` + `participantIds` / delete |
| `GET /api/households/{householdId}/months/{monthId}/settlement` | settlement only |
| `GET/POST /api/households/{householdId}/months/{monthId}/incomes` | list / add income |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}/incomes/{incomeId}` | read / replace / delete income |
| `GET/POST /api/households/{householdId}/months/{monthId}/expenses` | list / add expense |
| `GET/PUT/DELETE /api/households/{householdId}/months/{monthId}/expenses/{expenseId}` | read / replace / delete expense |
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
| Create/update/delete months, incomes, expenses | ✔ | ✔ |
| Rename/delete the household | | ✔ |
| Create/rename/delete members, unlink a member's account | | ✔ |
| List/create/revoke invitations | | ✔ |

- Not a member → `404` (the household "doesn't exist" for you). Member attempting an owner action → `403`.
- **Creating households** is limited to the emails in `Households:CreatorEmails` (e.g. `Households__CreatorEmails__0=you@gmail.com`); empty means nobody. Invited people don't need to be on the list.
- **Invitations** are by email. After sign-in the frontend calls `GET /api/me/invitations` and `POST …/{invitationId}/acceptance` for each, so the invited person is simply in. Gmail addresses match regardless of dots, `+suffix` or `googlemail.com`.

### Firebase setup

1. Create a Firebase project (or add Firebase to the Google Cloud project), enable **Authentication → Sign-in method → Google**.
2. Add the Vercel domain (and `localhost`) under **Authentication → Settings → Authorized domains**.
3. Give the API the project id: `Firebase__ProjectId=<project-id>`.

### Calling the API locally

There is deliberately no login bypass. Get an ID token from a signed-in frontend (browser console: `await firebase.auth().currentUser.getIdToken()`, or `await getAuth().currentUser.getIdToken()` with the modular SDK) and paste it into Swagger's **Authorize** button or the `@token` variable in `LifePuzzle.Api.http`. Tokens expire after an hour.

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
  --set-secrets ConnectionStrings__DefaultConnection=neon-pooled-connection:latest \
  --set-env-vars Firebase__ProjectId=<project-id>,Cors__AllowedOrigins__0=https://<your-app>.vercel.app,Households__CreatorEmails__0=<your-google-email>
```

- `--allow-unauthenticated` only means Cloud Run itself doesn't check Google IAM; the API requires a Firebase sign-in on every request except `/health`.
- The container listens on port 8080 (Cloud Run's default). Use `/health` as the startup/liveness probe; it doesn't touch the database, so probes don't keep Neon awake.
- HTTPS is terminated by Cloud Run; the app reads `X-Forwarded-Proto`/`X-Forwarded-For` and does not redirect to HTTPS itself.
- More frontend origins: `Cors__AllowedOrigins__1=…`, and so on. With no origins configured, browsers can't call the API cross-origin.
