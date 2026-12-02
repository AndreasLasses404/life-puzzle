# Life Puzzle — Google Login, Household Membership and Cloud Deployment — Design

Date: 2026-12-02
Status: Awaiting owner approval
Builds on: `2026-12-02-life-puzzle-budget-api-design.md` (branch `feature/household-budget-api`, PR #1)

## Intent

Today the API is anonymous: anyone who reaches it can read and change any household. The owner wants to sign in with Google, create households, and invite people (first their wife, later friends) into a household. Invited people should not have to manage anything: they sign in and are in. Separately, the API must be ready to run on Google Cloud Run, with the database on Neon and the frontend on Vercel.

## Goals

1. **Deployment readiness (Part 1):** the API runs correctly on Cloud Run behind Google's HTTPS proxy, talks to Neon, accepts calls from the Vercel frontend, and has a safe way to apply migrations.
2. **Login (Part 2):** every API call (except health and Swagger) requires a signed-in user. Sign-in is "Sign in with Google" through Firebase Authentication.
3. **Membership (Part 2):** a user only sees and changes households they are a member of; owners manage the household and invite people by email address; invited people are added automatically after signing in.

## Non-goals

- A frontend (Vercel app). Only the API contract it needs.
- Sign-in methods other than Google. (Firebase makes adding them a console setting later.)
- Transferring ownership, multiple owners, leaving a household, invite expiry, sending invite emails.
- Infrastructure-as-code or CI/CD pipelines. Deploying is documented as `gcloud` commands in the README.
- Migrating households created before this change to having an owner. Production starts empty; local dev data can be recreated.

## Anti-goals

- Storing passwords or running our own login. Firebase/Google own authentication.
- Revealing that a household exists to someone who isn't a member (non-members get 404, not 403).
- Secrets or the production connection string in the repo.

## Constraints

- Hosting: Cloud Run (API container), Neon (PostgreSQL), Vercel (frontend, different domain).
- One new NuGet package is approved: `Microsoft.AspNetCore.Authentication.JwtBearer` (version matching .NET 10 / the template's 10.0.x). No others.
- Everything else follows the existing project: Clean Architecture layers, one query/service per endpoint, `Result<T>`, Problem Details, tests with xUnit/Moq and Testcontainers.

## Approaches considered

| | Approach | Trade-off | Decision |
|---|---|---|---|
| A | **Validate Firebase tokens with JwtBearer; membership check in the API** (one lookup per household request) | Simple, all in this service, testable; one cheap DB lookup per request | **Chosen** |
| B | Household memberships as custom claims inside the Firebase token | No lookup, but new access only works after token refresh (up to 1 h) and needs the Firebase Admin SDK | Rejected |
| C | Postgres row-level security | Fights EF Core and Neon pooling; rules split between SQL and C# | Rejected |

Also decided earlier: login is not a separate service (Firebase is it); membership and invites live in this API as their own module, extractable later if a second app needs them. "Sign in with Google" goes through Firebase (with only the Google provider enabled) rather than Google's library directly, so more providers later need no API change.

## Decided by the owner

- Google sign-in only, for now.
- The owner creates households and invites people into them; invited people don't manage households or invites.
- Invites are by email address: when the invited person signs in with that Google account, they are added automatically. No invite emails are sent.
- Approach A; the JwtBearer package.
- Only people on an allowlist of email addresses may create households. Invited people can join without being on it.
- The owner can unlink a member's Google account: the member and their history stay, but that account loses access.

---

## Part 1 — Deployment readiness

Can be built and deployed before Part 2.

1. **Forwarded headers instead of HTTPS redirection.** Remove `UseHttpsRedirection()`. Add `UseForwardedHeaders` for `X-Forwarded-For` and `X-Forwarded-Proto`, trusting any proxy (clear `KnownNetworks`/`KnownProxies`), because Cloud Run's proxy addresses aren't fixed.
2. **CORS.** One policy from configuration `Cors:AllowedOrigins` (string array, e.g. the Vercel production URL and `http://localhost:3000`). Allows methods GET/POST/PUT/DELETE and headers `Authorization`, `Content-Type`. No origins configured → no cross-origin access. No credentials/cookies (auth is a bearer token).
3. **Connection string.** Remove the local default from `appsettings.json`. Put it in `appsettings.Development.json`. In production it comes only from the environment variable `ConnectionStrings__DefaultConnection`, filled from Google Secret Manager.
4. **Neon.** The app uses Neon's **pooled** connection string. Enable `EnableRetryOnFailure()` on the Npgsql provider so the first request after Neon wakes from idle doesn't fail. README recommends `SSL Mode=Require` and `Timeout=30` in the connection string. Cloud Run region should match the Neon region.
5. **Migrations at deploy time.** Keep auto-migration only in Development. Add a Dockerfile stage `migrations` that builds an EF Core migration bundle (`dotnet ef migrations bundle`) into an image whose entrypoint runs the bundle with `--connection` taken from an environment variable. It is run as a **Cloud Run job** with Neon's **direct** (non-pooled) connection string, before deploying a new API revision.
6. **Health endpoint.** `GET /health` using ASP.NET's built-in health checks (no extra package), unauthenticated, used as the Cloud Run startup/liveness probe. It reports the process is up; it does not query the database (avoids waking Neon on every probe).
7. **Port.** The container listens on 8080 (the .NET image default and Cloud Run's default `PORT`). No change needed; documented.
8. **README "Deploying" section:** Firebase/Google project prerequisites, Secret Manager secrets, building/pushing both images, running the migration job, deploying the service with env vars (`Firebase__ProjectId`, `Cors__AllowedOrigins__0`, connection string secret), plus the CORS and region notes.

---

## Part 2 — Login and household membership

### Authentication

- `AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(...)` with Authority `https://securetoken.google.com/{Firebase:ProjectId}`, valid issuer the same URL, valid audience `{Firebase:ProjectId}`. Google's signing keys are fetched automatically from the issuer's metadata.
- A fallback authorization policy requires an authenticated user on every endpoint. `/health` and Swagger (Development only) allow anonymous.
- Missing/invalid/expired token → `401`.
- **Current user** (Application abstraction `ICurrentUser`, implemented in Api from claims): `UserId` = token `sub` (Firebase UID), `Email` = `email` claim lower-cased, `EmailVerified` = `email_verified`, `DisplayName` = `name` claim (fallback: the part of the email before `@`).

### Domain changes

- **Member** gains `string? UserId` (max 128) and `MemberRole Role` (`Owner`, `Member`).
  - A member without `UserId` is allowed: it's a person who hasn't signed in yet (e.g. created for the wife before she accepts, or a child).
  - Unique index on (`HouseholdId`, `UserId`) where `UserId` is not null: a user is at most one member per household.
  - Methods: `LinkUser(string userId)` (only when not linked yet), and creation with a role.
- **Invitation** (new entity, owned by a household): `HouseholdId`, `Email` (normalized, max 320 — see "Email matching"), `MemberId?` (an existing unlinked member the invitee will become), `InvitedByUserId`, `CreatedAtUtc`. Unique on (`HouseholdId`, `Email`). Deleted when accepted or revoked; cascades with the household; the `MemberId` FK cascades with the member.

### Email matching (builder's call, not confirmed by the owner)

Invite emails and the signed-in user's email are compared after one normalization, in the Domain: trim, lower-case, and for `gmail.com`/`googlemail.com` addresses remove dots and any `+suffix` from the local part and use `gmail.com`. Gmail treats those forms as the same account, so an invite to `first.last@gmail.com` matches a sign-in as `firstlast@gmail.com`. The original address as typed is kept for display.

### Access rule (the single check)

Every route under `/api/households/{householdId}` goes through one endpoint filter that resolves the caller's role in that household:

- Not a member (or household doesn't exist) → `404 Household.NotFound`.
- Endpoint requires owner and caller is a member → `403` problem `Household.OwnerRequired`.
- Otherwise the request continues.

| Area | Member | Owner |
|---|---|---|
| Read household, members, months, entries, settlement | ✔ | ✔ |
| Create/update/delete months, incomes, expenses | ✔ | ✔ |
| Rename/delete household | | ✔ |
| Create/rename/delete members, unlink a member's account | | ✔ |
| List/create/revoke invitations | | ✔ |

### Endpoint changes

- `POST /api/households` — allowed only if the caller's email (normalized as in "Email matching") is in configuration `Households:CreatorEmails` (string array, set via environment variables such as `Households__CreatorEmails__0`); otherwise `403 Household.CreationNotAllowed`. An empty or missing list means nobody can create households. The caller becomes the household's first member with role `Owner`, `UserId` = caller, name = caller's `DisplayName`.
- `GET /api/households` — lists only households where the caller is a member (paginated, as before). `HouseholdResponse` gains `Role` (the caller's role in it).
- `GET /api/households/{householdId}` — as before, plus `Role`.
- `MemberResponse` gains `Role` and `IsLinked` (has a user). The `UserId` itself is not exposed.
- Deleting a member: existing 409 `Member.InUse` rule stays; additionally the owner cannot be deleted (`409 Member.IsOwner`).
- **Unlinking a member (owner only):** `DELETE /api/households/{householdId}/members/{memberId}/user-link` → `204`. Clears the member's `UserId` and `UserEmail`; the member, their name and all their entries stay, and the member can be linked again through a new invitation with that `memberId`. `409 Member.IsOwner` for the owner; `409 Member.NotLinked` if not linked. Domain: `Member.UnlinkUser()`; `LinkUser` stays "only when not linked".

### Invitations

- `GET /api/households/{householdId}/invitations` (owner) — pending invitations, paginated.
- `POST /api/households/{householdId}/invitations` (owner) — body `{ email, memberId? }` → `201` with `InvitationResponse(Id, HouseholdId, Email, MemberId, CreatedAtUtc)`.
  - `400` if the email is invalid, or `memberId` isn't an unlinked member of this household.
  - `409 Invitation.AlreadyExists` if a pending invitation exists for that email in this household.
  - `409 Invitation.AlreadyMember` if a member of this household is already linked to a user with that email. (Requires storing the linked user's email on the member, see below.)
- `DELETE /api/households/{householdId}/invitations/{invitationId}` (owner) — revoke, `204`.

**Accepting (invisible to the invited person).** The frontend calls these right after sign-in:

- `GET /api/me/invitations` — pending invitations for the caller's verified email, across households, with the household name.
- `POST /api/me/invitations/{invitationId}/acceptance` — joins that household and deletes the invitation; returns `201` with the `HouseholdResponse`. `404` if the invitation doesn't exist or isn't for the caller's email. `403` if the caller's email isn't verified (Google emails always are).
  - If the invitation has a `MemberId` and that member is still unlinked → link it to the caller.
  - Otherwise → create a new member with role `Member`, `UserId` = caller, name = caller's `DisplayName`.
  - If the caller is already a member of that household → just delete the invitation and return the household.

This replaces the `POST /api/me/invitations/accept` mentioned in conversation: a verb in the path breaks the project's REST rules, so acceptance is a sub-resource. The frontend accepts all pending invitations automatically; the person never sees it.

To support `Invitation.AlreadyMember`, Member also stores `string? UserEmail` (set when linked, lower-cased). It is not exposed in responses.

### Local development (builder's call, not confirmed by the owner)

No authentication bypass, not even in Development. Swagger gets a bearer "Authorize" button; the README explains getting an ID token from the Firebase project (e.g. from the frontend's dev console or a small documented `curl` against the Firebase sign-in REST API) and pasting it into Swagger or the `.http` file's `@token` variable. `Firebase:ProjectId` for local runs comes from user secrets or an environment variable.

### Tests

- Integration tests replace JWT validation with a test authentication scheme in `IntegrationTestWebAppFactory`, where a test chooses the user (uid, email, name) per request via a header the test scheme reads. One test proves the real configuration rejects a request without a token (`401`).
- Existing integration tests get a signed-in owner by default.
- New integration tests: creating a household with an email not on the allowlist → 403; unlinked member loses access (404) while their entries stay in the settlement; non-member gets 404 on every household route group; member gets 403 on owner-only actions; owner create → invite → invitee lists and accepts → invitee sees household and can add an expense; invite linked to an existing member keeps that member's entries; duplicate invite 409; `GET /api/households` only lists the caller's households; `/health` is anonymous.
- Unit tests for the new domain rules (link once, roles, email normalization) and the acceptance and invitation services.

## Left to the builder

- Exact names of the endpoint filter, `ICurrentUser` implementation and test auth scheme.
- Whether role lookup is cached per request (it only needs to run once per request).
- Dockerfile stage layout for the migration bundle, as long as one `docker build --target migrations` produces the job image.
- README wording.
