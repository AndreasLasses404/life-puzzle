# Caller's member id on households — design

Date: 2026-12-05 · Urd's Well card `469d0c79-1e73-4971-a7c6-c7abe263cfc0`

## Intent

The frontend must know which member the signed-in user is in each household. Almost every screen in the
"Family organizing app prototype" design depends on it ("Hi Alex", "You keep in December", "Your money",
"Mira sends you 3 485 kr"). Today `HouseholdResponse` carries the caller's `Role` but not their member id, and
`/api/me` only serves invitations, so the client cannot tell which member it is.

## Goals / non-goals

- Goal: every `HouseholdResponse` tells the caller their own member id in that household.
- Non-goal: a user profile endpoint, or the member's name in the response (the client reads it through
  `GET /api/households/{householdId}/members/{memberId}`).
- Anti-goal: a breaking change to existing fields or a database migration.

## Approaches

- **A — add `MemberId` to `HouseholdResponse` (chosen).** Additive, reuses the member lookup that already
  produces `Role`, and the frontend gets it from the call it already makes after sign-in.
- B — `GET /api/households/{householdId}/members/me`. An alias rather than a resource, plus an extra round trip
  per household.
- C — `GET /api/me` listing memberships. Duplicates `GET /api/households`.

## Design

- `HouseholdResponse` gains `Guid MemberId` (required in OpenAPI), documented as the caller's own member in
  the household, beside `Role`.
- Every producer sets it: `GET /api/households`, `GET /api/households/{id}`, `POST /api/households`,
  `PUT /api/households/{id}`, `POST /api/me/invitations/{id}/acceptance`.
- Repository lookups that return the caller's role also return their member id; create-household and
  accept-invitation pass the member they just created or linked.
- No schema change, no migration.

## Left to the builder

- Exact repository method shape (extend the existing role lookups or add one that returns both).
- Tests: unit tests for affected queries/services, integration assertions on each endpoint above, and the
  OpenAPI contract test covering the new required field.
