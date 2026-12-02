# Google Login, Household Membership and Cloud Deployment Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the LifePuzzle API deployable to Cloud Run with Neon and a Vercel frontend. Every call requires Firebase "Sign in with Google", and each user only reaches the households they are members of. Owners invite people by email.

**Architecture:** Part 1 hardens the existing app for Cloud Run: forwarded headers, CORS, health, a migration bundle, and retries for Neon. Part 2 validates Firebase ID tokens with `JwtBearer` and links `Member`s to Firebase users with a role. One endpoint filter guards every `/api/households/{householdId}` route by looking up the caller's role. `Invitation` entities are accepted through `/api/me/invitations/{id}/acceptance`.

**Tech Stack:** .NET 10 minimal API, EF Core 10 + Npgsql, `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15 (approved), xUnit + Moq, WebApplicationFactory + Testcontainers.

**Spec:** `docs/superpowers/specs/2026-12-02-auth-and-deployment-design.md` (builds on `2026-12-02-life-puzzle-budget-api-design.md`)

## Global Constraints

- Branch `feature/auth-and-deploy`. Follow the existing code's patterns: one query/service + interface per use case, `Result<T>`, `*Errors` factories in `Application/Common/Errors`, `Mapping/` extensions, primary constructors, `TreatWarningsAsErrors`.
- The only new package is `Microsoft.AspNetCore.Authentication.JwtBearer` (10.0.15) in `LifePuzzle.Api`.
- No auth bypass in any environment. No secrets in the repo. The production connection string comes only from the environment.
- Non-members get `404 Household.NotFound`. Members attempting owner-only actions get `403 Household.OwnerRequired`.
- Roles appear in responses as strings `"Owner"` / `"Member"`. Contracts stay free of Domain types.
- Emails are compared only via `EmailAddress.Normalize` (Task 3).
- Config keys: `Cors:AllowedOrigins` (string[]), `Firebase:ProjectId` (string, required at startup), `Households:CreatorEmails` (string[]).
- Commit after every task with the trailer `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **A user whose member was unlinked calls again with a still-valid token** → `404` on every household route; their entries still count in settlements. *(Task 6 test)*
2. **The invite email differs in case, dots or `googlemail.com` from the sign-in email** → the invite is still found and accepted. *(Task 3 unit + Task 7 integration test)*
3. **An invitation targets a member that was linked to someone else before acceptance** → acceptance creates a new member rather than failing or relinking. *(Task 7 unit test)*
4. **An invited user who is not on the creator allowlist** → can accept and use the household, but `POST /api/households` → `403`. *(Task 7 integration test)*
5. **A CORS preflight from the allowed origin asking for the `Authorization` header** → allowed. The same request from another origin → no `Access-Control-Allow-Origin`. *(Task 1 tests)*

---

## Part 1 — Deployment readiness

### Task 1: Cloud Run / Neon / Vercel readiness

**Files:**
- Modify: `src/LifePuzzle.Api/Program.cs`, `src/LifePuzzle.Api/appsettings.json`, `src/LifePuzzle.Api/appsettings.Development.json`, `src/LifePuzzle.Infrastructure/DependencyInjection.cs`, `Dockerfile`, `README.md`
- Create: `src/LifePuzzle.Api/Extensions/CorsExtensions.cs` (`AddConfiguredCors(this IServiceCollection, IConfiguration)`, policy name const `"Frontend"`)
- Test: `tests/LifePuzzle.IntegrationTests/Platform/PlatformTests.cs`; modify `IntegrationTestWebAppFactory` to set `Cors:AllowedOrigins:0 = "https://app.example.com"`

**Interfaces:**
- Produces: `GET /health` (anonymous); CORS policy `"Frontend"` applied globally; Dockerfile target `migrations`.

- [ ] **Step 1: Write failing tests** in `PlatformTests`:
  - `Health_ReturnsOk`: `GET /health` → `200`.
  - `CorsPreflight_FromAllowedOrigin_AllowsAuthorizationHeader`: `OPTIONS /api/households` with `Origin: https://app.example.com`, `Access-Control-Request-Method: GET`, `Access-Control-Request-Headers: authorization` → response has `Access-Control-Allow-Origin: https://app.example.com`, and `Access-Control-Allow-Headers` contains `authorization` (case-insensitive).
  - `CorsPreflight_FromUnknownOrigin_HasNoAllowOrigin`: same with `Origin: https://evil.example.com` → no `Access-Control-Allow-Origin` header.
- [ ] **Step 2: Run** `dotnet test tests/LifePuzzle.IntegrationTests --filter PlatformTests` → FAIL.
- [ ] **Step 3: Implement.**
  - `Program.cs`: remove `UseHttpsRedirection`. Configure `ForwardedHeadersOptions` with `XForwardedFor | XForwardedProto` and cleared `KnownIPNetworks`/`KnownProxies` (use whichever names .NET 10 exposes). Call `app.UseForwardedHeaders()` first. `AddConfiguredCors` + `app.UseCors("Frontend")`. `builder.Services.AddHealthChecks()` + `app.MapHealthChecks("/health")`.
  - CORS policy: `WithOrigins(origins)` from `Cors:AllowedOrigins` (empty array if missing), `WithMethods("GET","POST","PUT","DELETE")`, `WithHeaders("Authorization","Content-Type")`, no credentials.
  - Move `ConnectionStrings:DefaultConnection` from `appsettings.json` to `appsettings.Development.json`. Leave `docker-compose.yml` unchanged (it sets it via env).
  - Infrastructure: `UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure())`.
  - Dockerfile: add stage `migrations` (from `build`). It runs `dotnet tool restore` and `dotnet ef migrations bundle --project src/LifePuzzle.Infrastructure --startup-project src/LifePuzzle.Api -o /app/efbundle --self-contained -r linux-x64`, then a final image (`FROM base AS migrations-runtime`… or `mcr.microsoft.com/dotnet/runtime-deps:10.0`) whose entrypoint is `/bin/sh -c '/app/efbundle --connection "$MIGRATIONS_CONNECTION_STRING"'`. `docker build --target migrations` must produce that runnable image. Keep `final` as the default last stage.
  - README "Deploying to Google Cloud": prerequisites (Firebase project with the Google provider enabled and the Vercel domain under authorized domains; Artifact Registry; Secret Manager secrets `neon-pooled-connection`, `neon-direct-connection`). Build/push both images. `gcloud run jobs deploy … --set-secrets MIGRATIONS_CONNECTION_STRING=neon-direct-connection:latest` + `gcloud run jobs execute`. `gcloud run deploy … --set-secrets ConnectionStrings__DefaultConnection=neon-pooled-connection:latest --set-env-vars Firebase__ProjectId=…,Cors__AllowedOrigins__0=…,Households__CreatorEmails__0=…`. Notes: same region as Neon; `SSL Mode=Require;Timeout=30` in the connection strings; port 8080.
- [ ] **Step 4: Verify.** Run `dotnet test LifePuzzle.slnx` → all pass. Run `docker build --target migrations -t lifepuzzle-migrations .` → succeeds. Run `docker build -t lifepuzzle-api .` → succeeds. Remove both images afterwards.
- [ ] **Step 5: Commit** with `feat(deploy): prepare API for Cloud Run, Neon and a Vercel frontend`.

---

## Part 2 — Login and household membership

### Task 2: Authentication and the current user

**Files:**
- Modify: `src/LifePuzzle.Api/LifePuzzle.Api.csproj` (add JwtBearer 10.0.15), `Program.cs`, `tests/LifePuzzle.IntegrationTests/IntegrationTestWebAppFactory.cs` (unseal it, add `protected virtual bool UseTestAuthentication => true`, set `Firebase:ProjectId = "test-project"` and `Households:CreatorEmails:0/1 = owner@example.com, wife@example.com`, override `ConfigureClient` to add the default user header)
- Create: `src/LifePuzzle.Domain/Common/EmailAddress.cs` (moved here from Task 3 because `ICurrentUser` needs it; Task 3 adds its tests), `src/LifePuzzle.Application/Common/ICurrentUser.cs`, `src/LifePuzzle.Api/Authentication/FirebaseAuthenticationExtensions.cs` (`AddFirebaseAuthentication(this IServiceCollection, IConfiguration)`), `src/LifePuzzle.Api/Authentication/HttpContextCurrentUser.cs`, `tests/LifePuzzle.IntegrationTests/Auth/{TestAuthHandler,TestUser,RealAuthWebAppFactory,AuthenticationTests}.cs`

**Interfaces:**
- `public static class EmailAddress { public static string Normalize(string email); }`: trim, lower-case; for domains `gmail.com`/`googlemail.com`, remove `.` and anything from `+` in the local part, and use `gmail.com`.
- `public interface ICurrentUser { string UserId { get; } string Email { get; } bool EmailVerified { get; } string DisplayName { get; } }`. `Email` is already normalized. `DisplayName` = `name` claim, else the local part of the raw email.
- `HttpContextCurrentUser(IHttpContextAccessor)` registered scoped. It reads `sub`/`ClaimTypes.NameIdentifier`, `email`, `email_verified` and `name`, and throws `InvalidOperationException` if read without an authenticated user (that is a programming error).
- JwtBearer: `Authority = $"https://securetoken.google.com/{projectId}"`, `TokenValidationParameters { ValidIssuer = same, ValidAudience = projectId }`, `MapInboundClaims = false`. A missing `Firebase:ProjectId` throws at startup, like the connection string does.
- Fallback policy: `RequireAuthenticatedUser()`. `/health` gets `.AllowAnonymous()`. Swagger gets a bearer security definition plus a requirement.
- Test scheme `"Test"`: `TestAuthHandler` reads header `X-Test-User` with value `uid|email|name` (email verified). No header → `AuthenticateResult.NoResult()`. `TestUser(string Uid, string Email, string Name)` with statics `Owner("owner-uid","owner@example.com","Owner")`, `Wife("wife-uid","wife@example.com","Wife")`, `Friend("friend-uid","friend@example.com","Friend")` (not on the allowlist), and `ToHeader()`.
- Factory: when `UseTestAuthentication`, `ConfigureTestServices` adds the `"Test"` scheme and makes it the default authenticate/challenge scheme. `ConfigureClient` adds `X-Test-User: Owner`. Add `public HttpClient CreateClientFor(TestUser user)`. `RealAuthWebAppFactory` overrides `UseTestAuthentication => false`.

- [ ] **Step 1: Write failing tests** in `AuthenticationTests`:
  - (`IClassFixture<RealAuthWebAppFactory>`) `Request_WithoutToken_Returns401`: `GET /api/households` → `401`.
  - (same fixture) `Request_WithInvalidToken_Returns401`: `Authorization: Bearer not-a-jwt` → `401`.
  - (same fixture) `Health_WithoutToken_Returns200`.
  - (`IClassFixture<IntegrationTestWebAppFactory>`) `Request_FromClientWithoutUserHeader_Returns401`: a client created with the header removed → `401`.
- [ ] **Step 2: Run** `dotnet test tests/LifePuzzle.IntegrationTests` → the new tests FAIL. All existing tests must still be green or compile-fail only because of the new files.
- [ ] **Step 3: Implement** as specified. `Program.cs` order: `UseForwardedHeaders` → `UseExceptionHandler` → `UseCors` → `UseAuthentication` → `UseAuthorization` → map endpoints.
- [ ] **Step 4: Run** `dotnet test LifePuzzle.slnx` → all pass. Existing tests pass because the default client is the signed-in Owner.
- [ ] **Step 5: Commit** with `feat(auth): require Firebase sign-in on every endpoint`.

---

### Task 3: Domain — roles, user links, invitations, email normalization

**Files:**
- Create: `src/LifePuzzle.Domain/Members/MemberRole.cs`, `src/LifePuzzle.Domain/Invitations/Invitation.cs`
- Modify: `src/LifePuzzle.Domain/Members/Member.cs`
- Test: `tests/LifePuzzle.UnitTests/Domain/{EmailAddressTests,MemberTests,InvitationTests}.cs`

**Interfaces:**
- `enum MemberRole { Owner = 1, Member = 2 }`
- `Member`: add `const int MaxUserIdLength = 128`, `string? UserId`, `string? UserEmail`, `MemberRole Role`, `bool IsLinked => UserId is not null`.
  - `static Member Create(Guid householdId, string name, MemberRole role = MemberRole.Member)`
  - `static Member CreateLinked(Guid householdId, string name, MemberRole role, string userId, string userEmail)`
  - `void LinkUser(string userId, string userEmail)` throws `DomainException` if already linked, or if `userId` is blank or longer than 128. It stores `EmailAddress.Normalize(userEmail)`.
  - `void UnlinkUser()` throws if not linked, or if `Role == Owner`.
- `Invitation : AuditableEntity`: `const int MaxEmailLength = 320`; `Guid HouseholdId`, `string Email` (as typed, trimmed), `string NormalizedEmail`, `Guid? MemberId`, `string InvitedByUserId`; `static Invitation Create(Guid householdId, string email, Guid? memberId, string invitedByUserId)` throws on blank or too-long email; `bool IsFor(string email) => NormalizedEmail == EmailAddress.Normalize(email)`.

- [ ] **Step 1: Write failing tests:**

| Test | Assertion |
|---|---|
| `EmailAddress.Normalize_GmailVariants_AreEqual` (Theory) | `"First.Last+x@GoogleMail.com"`, `" firstlast@gmail.com "` → both `"firstlast@gmail.com"` |
| `EmailAddress.Normalize_OtherDomains_KeepDotsAndPlus` | `"A.B+c@Example.com"` → `"a.b+c@example.com"` |
| `Member.Create_DefaultsToMemberRoleUnlinked` | `Role == Member`, `IsLinked == false` |
| `Member.LinkUser_SetsUserAndNormalizedEmail` | `UserId == "uid"`, `UserEmail == "firstlast@gmail.com"` from `"First.Last@gmail.com"` |
| `Member.LinkUser_WhenAlreadyLinked_Throws` | `DomainException` |
| `Member.UnlinkUser_ClearsLink` | `UserId` and `UserEmail` null |
| `Member.UnlinkUser_Owner_Throws` / `_NotLinked_Throws` | `DomainException` |
| `Invitation.Create_NormalizesEmail` | `Email == "First.Last@gmail.com"`, `NormalizedEmail == "firstlast@gmail.com"` |
| `Invitation.IsFor_MatchesGmailVariant` | `IsFor("firstlast@googlemail.com")` is true |
| `Invitation.Create_WithBlankEmail_Throws` | `DomainException` |

- [ ] **Step 2: Run** `dotnet test tests/LifePuzzle.UnitTests` → FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test tests/LifePuzzle.UnitTests` → all pass.
- [ ] **Step 5: Commit** with `feat(domain): add member roles, user links and invitations`.

---

### Task 4: Persistence for membership and invitations

**Files:**
- Modify: `MemberConfiguration.cs`, `AppDbContext.cs` (DbSet `Invitations`), `Application/Repositories/{IMemberRepository,IHouseholdRepository}.cs` and their implementations, `Infrastructure/DependencyInjection.cs`
- Create: `Infrastructure/Persistence/Configurations/InvitationConfiguration.cs`, `Application/Repositories/IInvitationRepository.cs`, `Infrastructure/Persistence/Repositories/InvitationRepository.cs`, migration `AddMembershipAndInvitations`

**Interfaces** (all take a trailing `CancellationToken`):
- `IMemberRepository` adds: `Task<MemberRole?> GetRoleAsync(Guid householdId, string userId)`; `Task<Member?> GetByUserAsync(Guid householdId, string userId)`; `Task<bool> IsLinkedToEmailAsync(Guid householdId, string normalizedEmail)`.
- `IHouseholdRepository` adds: `Task<(IReadOnlyList<(Household Household, MemberRole Role)> Items, int TotalCount)> GetPagedForUserAsync(string userId, int skip, int take)`.
- `IInvitationRepository`: `GetAsync(Guid householdId, Guid invitationId)`, `GetByIdAsync(Guid invitationId)`, `GetPagedAsync(Guid householdId, int skip, int take)` (by `CreatedAtUtc`), `ExistsAsync(Guid householdId, string normalizedEmail)`, `GetPagedForEmailAsync(string normalizedEmail, int skip, int take) → (IReadOnlyList<(Invitation Invitation, string HouseholdName)> Items, int TotalCount)`, `Add`, `Remove`, `SaveChangesAsync`.
- EF:
  - `Members`: `UserId` max 128; `UserEmail` max 320; `Role` stored as string max 20; filtered unique index (`HouseholdId`, `UserId`) `HasFilter("\"UserId\" IS NOT NULL")`; index on `UserId`.
  - `Invitations` table: `Email` and `NormalizedEmail` max 320, `InvitedByUserId` max 128, unique (`HouseholdId`, `NormalizedEmail`), index on `NormalizedEmail`, FK `HouseholdId` cascade, FK `MemberId` → `Members` cascade.
  - Existing member rows get `Role` default `"Member"` in the migration.

- [ ] **Step 1: Implement** the interfaces, configurations and repositories. Read methods use `AsNoTracking()` except `Get*` methods used for mutation (`GetAsync`, `GetByIdAsync`, `GetByUserAsync`).
- [ ] **Step 2: Generate** the migration with `dotnet ef migrations add AddMembershipAndInvitations --project src/LifePuzzle.Infrastructure --startup-project src/LifePuzzle.Api --output-dir Persistence/Migrations`. Check that it has the filtered unique index and the default `'Member'` on `Role`. (The design-time factory needs `Firebase:ProjectId`. If startup throws, set `Firebase__ProjectId=design-time` in the command's environment.)
- [ ] **Step 3: Verify.** `dotnet build LifePuzzle.slnx` → 0 warnings. `dotnet test LifePuzzle.slnx` → all pass. The migration runs against Testcontainers in every integration test.
- [ ] **Step 4: Commit** with `feat(infrastructure): persist member roles, user links and invitations`.

---

### Task 5: Household ownership, the access check, and creator allowlist

**Files:**
- Modify: `Application/Common/Errors/{ErrorType,HouseholdErrors,MemberErrors}.cs`, `Api/Extensions/ResultExtensions.cs` (`Forbidden` → 403), `Contracts/Households/HouseholdResponse.cs` (+`string Role`), `Contracts/Members/MemberResponse.cs` (+`string Role`, `bool IsLinked`), `Mapping/{HouseholdMapping,MemberMapping}.cs`, `Services/CreateHousehold/*`, `Queries/GetHouseholds/*`, `Queries/GetHouseholdById/*`, `Services/DeleteMember/DeleteMemberService.cs`, the 4 endpoint classes (apply the filter), `Application/DependencyInjection.cs`, `Program.cs` (bind options)
- Create: `Application/Common/HouseholdOptions.cs` (`sealed class HouseholdOptions { public const string SectionName = "Households"; public List<string> CreatorEmails { get; init; } = []; }`); `Application/Queries/GetHouseholdAccess/{IGetHouseholdAccessQuery,GetHouseholdAccessQuery,HouseholdAccessRequest}.cs`; `Api/Endpoints/HouseholdAccess/{HouseholdAccessFilter,RequireHouseholdOwnerAttribute,HouseholdAccessExtensions}.cs`
- Test: `tests/LifePuzzle.UnitTests/Application/{Services/CreateHouseholdServiceTests,Queries/GetHouseholdAccessQueryTests}.cs`, `DeleteMemberServiceTests` (add a case), `tests/LifePuzzle.IntegrationTests/Auth/HouseholdAccessTests.cs`, plus updates to existing integration tests (see Step 4)

**Interfaces:**
- `ErrorType.Forbidden`. `Error.Forbidden(code, message)`. `HouseholdErrors.OwnerRequired()` and `HouseholdErrors.CreationNotAllowed()` (both Forbidden). `MemberErrors.IsOwner(Guid)` (Conflict).
- `HouseholdAccessRequest(Guid HouseholdId, bool OwnerRequired)`. `IGetHouseholdAccessQuery : IQuery<HouseholdAccessRequest, MemberRole>` uses `ICurrentUser` + `IMemberRepository.GetRoleAsync`: no role → `HouseholdErrors.NotFound`; `OwnerRequired && role != Owner` → `OwnerRequired`.
- `HouseholdAccessFilter : IEndpointFilter` reads route value `householdId`. `OwnerRequired` is true when the endpoint has `RequireHouseholdOwnerAttribute` metadata. On failure it returns `result.ToProblem()`. Extensions: `RouteGroupBuilder RequireHouseholdMember(this RouteGroupBuilder)` (adds the filter) and `TBuilder RequireHouseholdOwner<TBuilder>(this TBuilder) where TBuilder : IEndpointConventionBuilder` (adds the attribute as metadata). One lookup per request.
- Wiring:
  - `HouseholdEndpoints`: `GET/POST /api/households` stay unfiltered. `GET/PUT/DELETE /api/households/{householdId}` move into a sub-group with `RequireHouseholdMember()`, and PUT/DELETE also get `RequireHouseholdOwner()`.
  - Members, months and entries groups: `RequireHouseholdMember()`. Member POST/PUT/DELETE: `RequireHouseholdOwner()`.
- `CreateHouseholdService(IHouseholdRepository, IMemberRepository, ICurrentUser, IOptions<HouseholdOptions>)`:
  - If `CreatorEmails.Select(EmailAddress.Normalize)` doesn't contain `currentUser.Email`, return `CreationNotAllowed`.
  - Otherwise add the household plus `Member.CreateLinked(household.Id, currentUser.DisplayName, Owner, currentUser.UserId, currentUser.Email)` and save once.
  - Return `HouseholdResponse` with `Role = "Owner"`.
- `GetHouseholdsQuery` uses `GetPagedForUserAsync(currentUser.UserId, …)`. `GetHouseholdByIdQuery` gets the role from `IMemberRepository.GetRoleAsync`.
- `HouseholdMapping.ToResponse(this Household, MemberRole role)`. `MemberMapping` maps `Role.ToString()` and `IsLinked`.
- `DeleteMemberService`: a member with `Role == Owner` → `MemberErrors.IsOwner` (checked before `Member.InUse`).

- [ ] **Step 1: Write failing tests.**
  - Unit `CreateHouseholdServiceTests`: `ExecuteAsync_CallerNotOnAllowlist_ReturnsCreationNotAllowed` (`Add` never called); `ExecuteAsync_CallerOnAllowlistInOtherCase_CreatesHouseholdWithLinkedOwner` (allowlist `"Owner@Example.com"`; the added member has `Role == Owner` and `UserId == currentUser.UserId`; `SaveChangesAsync` called once).
  - Unit `GetHouseholdAccessQueryTests`: `NotMember_ReturnsNotFound`; `MemberWhenOwnerRequired_ReturnsOwnerRequired`; `OwnerWhenOwnerRequired_ReturnsOwner`.
  - Unit `DeleteMemberServiceTests.ExecuteAsync_Owner_ReturnsIsOwner`.
  - Integration `HouseholdAccessTests` (default client = Owner; `CreateClientFor(TestUser.Friend)` = outsider):
    - `CreateHousehold_ByUserNotOnAllowlist_ReturnsForbidden`
    - `CreateHousehold_MakesCallerOwnerMember` (members list has one member with `Role == "Owner"`, `IsLinked == true`, `Name == "Owner"`)
    - `ListHouseholds_OnlyReturnsCallersHouseholds` (the Friend's list doesn't contain the Owner's household)
    - `NonMember_GetsNotFound_OnEveryRouteGroup` (Theory over `""`, `"/members"`, `"/months"`, `"/months/{monthId}/incomes"`)
    - `DeleteOwnerMember_ReturnsConflict`
- [ ] **Step 2: Run** both test projects → the new tests FAIL.
- [ ] **Step 3: Implement** as specified. Register `IHttpContextAccessor`, `ICurrentUser` and `IGetHouseholdAccessQuery`. Bind `HouseholdOptions` from `Households` in `Program.cs`.
- [ ] **Step 4: Update existing integration tests** for the new fact that every household starts with its owner as a member:
  - `MonthsEndpointsTests`:
    - `CreateMonth_WithoutParticipantIds_IncludesAllMembers` expects owner + A + B.
    - `CreateMonth_InHouseholdWithoutMembers_ReturnsBadRequest` is now impossible. Replace it with `CreateMonth_DefaultParticipants_IncludeOwner`.
    - `MemberAddedLater_DoesNotChangeExistingMonth` expects 3 participants and food share 300.
    - `GetSettlement_ReturnsSettlementForMonth` expects food share 333.33.
  - `MonthEntriesEndpointsTests.SetupTwoMemberMonthAsync` and `GetMonth_ThreeMembers_*` create months with explicit `participantIds`.
  - `MembersEndpointsTests` round-trip list `TotalCount == 2`.
  - Change no assertion about settlement amounts. If one fails for another reason, debug it.
- [ ] **Step 5: Run** `dotnet test LifePuzzle.slnx` → all pass.
- [ ] **Step 6: Commit** with `feat: household owners, membership check and creator allowlist`.

---

### Task 6: Unlinking a member

**Files:**
- Create: `Application/Services/UnlinkMember/{IUnlinkMemberService,UnlinkMemberService}.cs`
- Modify: `MemberErrors.cs` (+`NotLinked`), `MemberEndpoints.cs`, `Application/DependencyInjection.cs`
- Test: `tests/LifePuzzle.UnitTests/Application/Services/UnlinkMemberServiceTests.cs`, `tests/LifePuzzle.IntegrationTests/Auth/UnlinkMemberTests.cs`

**Interfaces:**
- `IUnlinkMemberService : IService<MemberKey, Unit>`: member missing → `Member.NotFound`; owner → `Member.IsOwner`; not linked → `MemberErrors.NotLinked` (Conflict); else `member.UnlinkUser()` + save.
- `DELETE /api/households/{householdId}/members/{memberId}/user-link` → 204. Owner only. Route name `UnlinkMember`.
- Integration tests need a linked non-owner member, and the only way to get one is an invitation (Task 7). So this task's integration test seeds one directly through `AppDbContext` from the factory's `Services` (`Member.CreateLinked(..., Member, TestUser.Wife.Uid, TestUser.Wife.Email)`).

- [ ] **Step 1: Write failing tests.**
  - Unit: `ExecuteAsync_Owner_ReturnsIsOwner`; `ExecuteAsync_NotLinked_ReturnsNotLinked`; `ExecuteAsync_Linked_UnlinksAndSaves`.
  - Integration `UnlinkedMember_LosesAccessButKeepsEntries`:
    1. Owner creates a household and seeds Wife as a linked member.
    2. Owner creates a month with participants [owner, wife] and adds an income for Wife.
    3. The Wife client gets `200` on the month.
    4. Owner calls `DELETE …/members/{wifeMemberId}/user-link` → `204`.
    5. The Wife client gets `404` on the month.
    6. The Owner's month detail still contains Wife's income, and the settlement still lists her.
  - Integration `UnlinkMember_ByMember_ReturnsForbidden` (Wife tries to unlink the owner → 403).
- [ ] **Step 2: Run** both test projects → the new tests FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test LifePuzzle.slnx` → all pass.
- [ ] **Step 5: Commit** with `feat: let owners unlink a member's account`.

---

### Task 7: Invitations and acceptance

**Files:**
- Create: Contracts `Invitations/{CreateInvitationRequest,InvitationResponse,MyInvitationResponse}.cs`; Application `Common/Errors/InvitationErrors.cs`, `Mapping/InvitationMapping.cs`, use cases `GetInvitations`, `CreateInvitation`, `DeleteInvitation`, `GetMyInvitations`, `AcceptInvitation`; Api `Endpoints/Invitations/InvitationEndpoints.cs`, `Endpoints/Me/MeEndpoints.cs`
- Modify: `Application/DependencyInjection.cs`, `ApiClientExtensions.cs` (+`InviteAsync(householdId, email, memberId?)`, +`AcceptAllInvitationsAsync()`), `MemberEndpoints`/README as needed
- Test: `tests/LifePuzzle.UnitTests/Application/Services/{CreateInvitationServiceTests,AcceptInvitationServiceTests}.cs`, `tests/LifePuzzle.IntegrationTests/Invitations/InvitationsEndpointsTests.cs`

**Interfaces:**
- `CreateInvitationRequest { [Required, EmailAddress, MaxLength(320)] string Email; Guid? MemberId }`.
- `InvitationResponse(Guid Id, Guid HouseholdId, string Email, Guid? MemberId, DateTimeOffset CreatedAtUtc)`. `MyInvitationResponse(Guid Id, Guid HouseholdId, string HouseholdName, DateTimeOffset CreatedAtUtc)`.
- `InvitationErrors`: `NotFound(Guid)` (404 `Invitation.NotFound`), `AlreadyExists` (409), `AlreadyMember` (409), `InvalidMember(Guid)` (400 Validation, `Invitation.InvalidMember`), `EmailNotVerified` (403 Forbidden).
- Routes:

| Endpoint | Use case | Access |
|---|---|---|
| `GET /api/households/{householdId}/invitations` | `GetInvitationsQuery` (`GetInvitationsRequest(Guid HouseholdId, PagedRequest Paging)`) | owner |
| `POST …/invitations` | `CreateInvitationService` (`CreateInvitationCommand(Guid HouseholdId, CreateInvitationRequest Body)`) → 201 at `GetInvitations` list location | owner |
| `DELETE …/invitations/{invitationId}` | `DeleteInvitationService` (`InvitationKey(Guid HouseholdId, Guid InvitationId)`) → 204 | owner |
| `GET /api/me/invitations` | `GetMyInvitationsQuery` (`PagedRequest`) | signed in |
| `POST /api/me/invitations/{invitationId}/acceptance` | `AcceptInvitationService` (`Guid`) → 201 `HouseholdResponse`, `Location` = the household | signed in |

- `CreateInvitationService` checks in this order:
  1. `memberId` given and (not in household or already linked) → `InvalidMember`.
  2. `IMemberRepository.IsLinkedToEmailAsync(householdId, Normalize(email))` → `AlreadyMember`.
  3. `IInvitationRepository.ExistsAsync` → `AlreadyExists`.
  4. Otherwise `Invitation.Create(..., currentUser.UserId)`.
- `GetMyInvitationsQuery`: `!currentUser.EmailVerified` → `EmailNotVerified`; else `GetPagedForEmailAsync(currentUser.Email)`.
- `AcceptInvitationService`:
  1. Invitation missing, or `!invitation.IsFor(currentUser.Email)` → `NotFound`.
  2. Not verified → `EmailNotVerified`.
  3. The caller already has a member in that household (`GetByUserAsync`) → remove the invitation, save, return the household with that role.
  4. `MemberId` set and that member exists in the household and is unlinked → `LinkUser`.
  5. Otherwise add `Member.CreateLinked(householdId, DisplayName, Member, uid, email)`.
  6. Remove the invitation, save once, return `HouseholdResponse` with `Role = "Member"`.

- [ ] **Step 1: Write failing tests.**
  - Unit `CreateInvitationServiceTests`: `MemberIdAlreadyLinked_ReturnsInvalidMember`; `EmailAlreadyMember_ReturnsAlreadyMember`; `PendingExists_ReturnsAlreadyExists`; `Valid_AddsInvitation`.
  - Unit `AcceptInvitationServiceTests`:
    - `ForOtherEmail_ReturnsNotFound`
    - `WithUnlinkedMemberId_LinksThatMember`
    - `WithMemberIdLinkedMeanwhile_CreatesNewMember` (Review Focus 3)
    - `CallerAlreadyMember_RemovesInvitationOnly`
    - `EmailNotVerified_ReturnsForbidden`
  - Integration `InvitationsEndpointsTests`:
    - `InviteAndAccept_InviteeSeesHouseholdAndCanAddExpense`: Owner invites `wife@example.com`; Wife `GET /api/me/invitations` has 1; Wife accepts → 201; Wife's `GET /api/households` contains it with `Role == "Member"`; Wife adds an expense → 201.
    - `Invite_LinkedToExistingMember_KeepsTheirEntries`: Owner creates member "Wife", a month with her as participant and an income for her, then invites with that `memberId`. After the Wife accepts, the members list shows that member `IsLinked`, with no extra member, and the month still has her income.
    - `Invite_WithGmailVariant_IsAccepted`: invite `"Friend.X@GoogleMail.com"`, accept as `TestUser("fx-uid","friendx@gmail.com","FX")` → 201 (Review Focus 2).
    - `InvitedUserNotOnAllowlist_CanJoinButNotCreate`: Friend accepts an invite and can GET the household, but `POST /api/households` → 403 (Review Focus 4).
    - `DuplicateInvite_ReturnsConflict`
    - `InviteExistingMemberEmail_ReturnsConflict`
    - `AcceptSomeoneElsesInvitation_ReturnsNotFound`
    - `MemberCannotInvite_ReturnsForbidden` (after joining, the Wife tries to POST an invitation → 403)
    - `RevokeInvitation_ThenAccept_ReturnsNotFound`
- [ ] **Step 2: Run** both test projects → the new tests FAIL.
- [ ] **Step 3: Implement.** The invitation group uses `RequireHouseholdMember()` + `RequireHouseholdOwner()` on all three routes. The me group uses only the fallback auth policy.
- [ ] **Step 4: Run** `dotnet test LifePuzzle.slnx` → all pass.
- [ ] **Step 5: Commit** with `feat: invite people to a household by email`.

---

### Task 8: Docs, `.http` file and final verification

**Files:**
- Modify: `README.md` (an Authentication section covering Firebase setup, the allowlist, how to get a local ID token and paste it in Swagger/`.http`, and the roles table from the spec; add the new endpoints to the endpoint table), `src/LifePuzzle.Api/LifePuzzle.Api.http` (an `@token` variable and an `Authorization: Bearer {{token}}` header on every request; add invitation, me and unlink requests)

- [ ] **Step 1: Update** the README and the `.http` file.
- [ ] **Step 2: Verify.** `dotnet build LifePuzzle.slnx` → 0 warnings. `dotnet test LifePuzzle.slnx` → all pass. `docker build -t lifepuzzle-api .` and `docker build --target migrations -t lifepuzzle-migrations .` → both succeed (remove the images afterwards).
- [ ] **Step 3: Commit** with `docs: document authentication, invitations and deployment`.
