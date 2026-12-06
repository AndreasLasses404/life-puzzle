# Member kind (Adult/Child) and household currency — design

Date: 2026-12-06

## Intent

The client's Settings screen needs a few things the API cannot express today: whether a member is an adult or a
child (children should not be pre-selected when a new month is created) and which currency the household shows its
amounts in. The rest of the Settings screen is either frontend-only or deferred; this spec records those decisions so
they are not rediscovered later.

## Goals / non-goals

- Goal: a member has a `kind`, `Adult` or `Child`, set by the owner on create and update. `POST /months` without
  `participantIds` leaves children out.
- Goal: a household has a `currency`, a 3-letter uppercase ISO 4217 code (default `SEK`), set on create and update and
  returned on every household response.
- Non-goal: any change to `MemberRole` or permissions. Children have the same access as other members; "Admin" in the
  client is the existing Owner.
- Non-goal: storing member colours or avatars.
- Non-goal: token/bearer invite links, invitation statuses or expiry, sending invitation emails.
- Non-goal (deferred): "Invite to the app", i.e. letting people who are not in `Households:CreatorEmails` create
  households. `CreateHouseholdService` and the allowlist stay unchanged.
- Non-goal (deferred): notification preferences and push delivery, bill due dates, a household time zone.
- Non-goal: currency conversion, several currencies per household, symbols or locale formatting on the server.
- Non-goal: changes to `/months/next`, `PUT /months/{monthId}` participant handling or the settlement calculation.

## Decisions (the brainstorm's answers)

- **Q1 — scope.** Only the member kind and the household currency change the API. Member colour, the "Copy invite
  link" action and invitation status are frontend-only; "Invite to the app" and notifications/push are deferred.
- **Member colour** is derived in the client from the member id. Nothing is stored and the API does not change.
- **Copy invite link** is a client deep link to an existing invitation id. It is still bound to the invited email:
  `POST /api/me/invitations/{id}/acceptance` only accepts for the invited address. There are no token invites.
- **Invitation status** is not stored, because every listed invitation is pending: accepting or revoking deletes the
  invitation.
- **"Invite to the app"** (lifting `Households:CreatorEmails`) and **notification preferences / push delivery** are
  deferred non-goals.
- **Q2 — kind.** The owner sets `kind` when creating or updating a member. It defaults to `Adult`, including for
  existing members. The owner must be `Adult`. `POST /months` without `participantIds` uses only adults;
  `/months/next` copies the source month's participants unchanged. A member who joins through an invitation without a
  `memberId` is an `Adult`; linking to an existing Child member keeps that member's kind. Children have no permission
  or linking restrictions.
- **Q3 — omitted values.** `kind` on member `PUT` and `currency` on household `PUT` are optional; omitting them keeps
  the current value, so clients that only send `name` keep working.
- **Q4 — currency.** Validated by format only: `^[A-Z]{3}$`, with no list of real currencies. Default `SEK`. The API
  stores no symbol and changing the currency never converts any amount.

## Approaches considered

- **Kind: a separate `MemberKind` enum (chosen)** vs. a new `MemberRole` value. Many checks compare
  `Role == MemberRole.Owner` for permissions; mixing "child" into the role would risk changing them. A separate
  property cannot affect them.
- **Default participants: a new `GetAdultIdsAsync` (chosen)** vs. changing `GetIdsAsync`. `GetIdsAsync` is used by
  five services (months, schedule events) that need all members. Given `participantIds` are still validated against
  all member ids, so children can be added explicitly.
- **Owner-to-Child guard: a service check returning `409 Member.IsOwner` (chosen)**, with the domain method throwing
  `DomainException` as well, so the exception stays a programming-error guard (as in the month-status design).
- **Request validation: string + `[AllowedValues]` / `[RegularExpression]` (chosen)** vs. enum binding. It follows
  the month status endpoint and gives `400` through `AddValidation()` for bad values; nullable properties give
  "omitted keeps current".
- **Currency: a string on `Household` with a domain format check (chosen)** vs. a value object or lookup table.
  Format validation is all the requirement asks for.

## Design

### Domain

- `MemberKind { Adult, Child }`. `Member.Kind` has a private setter. `Member.Create(householdId, name, role, kind)` and
  `CreateLinked(..., kind)` take an optional kind (default `Adult`). `Member.SetKind(kind)` changes it; an undefined
  value, or `Child` on an `Owner`, throws `DomainException`. `Create` also rejects `Child` for an `Owner`.
- `Household.Currency` (private setter), `DefaultCurrency = "SEK"`. `Household.Create(name, currency = null)` and
  `ChangeCurrency(currency)` validate `^[A-Z]{3}$` (ASCII only) and throw `DomainException` otherwise.

### Persistence

- `Members.Kind`: string, `varchar(20)`, `HasConversion<string>()`, `HasDefaultValue(Adult)`, `HasSentinel(0)`, as `Role`.
- `Households.Currency`: string, `varchar(3)`, required.
- One migration, `AddMemberKindAndHouseholdCurrency`: adds both columns with the defaults `Adult` / `SEK`, so existing
  rows are backfilled. The household default is dropped afterwards (the model has none); the member default stays,
  as for `Role`.
- `IMemberRepository.GetAdultIdsAsync(householdId)`: ids of `Adult` members in the same order as `GetIdsAsync`.

### Application and API

- `CreateMemberRequest.Kind` and `UpdateMemberRequest.Kind`: `string?`, `[AllowedValues("Adult", "Child", null)]`.
  `MemberResponse.Kind` is mapped in `MemberMapping`, so every member endpoint returns it.
- `CreateMemberService` creates with the requested kind (default `Adult`). `UpdateMemberService` returns
  `409 Member.IsOwner` when `kind = Child` is requested for the owner (nothing changes, not even the name);
  otherwise it renames and sets the kind when one is given.
- `CreateHouseholdRequest.Currency` and `UpdateHouseholdRequest.Currency`: `string?`,
  `[RegularExpression("^[A-Z]{3}$")]`. `HouseholdResponse.Currency` is mapped in `HouseholdMapping`, which every
  household response uses (list, get, create, update, invitation acceptance). The create service still checks the
  creator allowlist exactly as before.
- `CreateMonthService`: default participants come from `GetAdultIdsAsync`; validation of given ids still uses
  `GetIdsAsync`. A household without adults still fails with `Month.InvalidParticipants`.
- `AcceptInvitationService` needs no logic change: a new joiner gets the `Adult` default, a linked existing member
  keeps its kind.

### Documentation

README: Domain section (kind, default participants, currency as a display code without conversion), endpoint table
rows for households, members and months, and the Invitations bullet (a shareable link is the frontend's deep link to
an invitation id and only works for the invited email).

## Testing

- Unit: `MemberTests` (default, change, owner guard), `HouseholdTests` (default, valid/invalid formats, change),
  `CreateMonthServiceTests` (adults only, explicit children), `CreateNextMonthServiceTests` (children copied),
  create/update member and household service tests, `AcceptInvitationServiceTests` (Adult default, Child kept).
- Integration: member create/update kind (default, omitted keeps current, invalid 400, owner 409 unchanged),
  household create/update currency (default, omitted keeps current, invalid 400, amounts unchanged), default month
  participants excluding children, explicit children, `/months/next` copying children, and `OpenApiContractTests`
  for the new fields.
