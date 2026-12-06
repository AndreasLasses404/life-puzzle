# Member Kind and Household Currency Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Members carry an `Adult`/`Child` kind (children are left out of default month participants) and households carry a display currency code.

**Architecture:** Kind and currency live on the `Member` and `Household` entities with domain validation. Request DTOs use nullable strings with DataAnnotations so omitted values keep the current value. One migration adds both columns with backfilled defaults.

**Tech Stack:** .NET 10 minimal API, EF Core + PostgreSQL, xUnit + Moq, WebApplicationFactory + Testcontainers.

**Spec:** `docs/superpowers/specs/2026-12-06-member-kind-and-household-currency-design.md`

## Global Constraints

- Follow README conventions: one query/service per endpoint, `Result<T>` for expected failures, repositories own database access, DataAnnotations on request DTOs.
- Out of scope: `MemberRole`/permissions, colours, token invites, invitation status, "Invite to the app", notifications, currency conversion, `/months/next`, `PUT /months/{id}`.

## Review Focus

- `GetIdsAsync` is unchanged; only `CreateMonthService` uses the new `GetAdultIdsAsync`, and given ids are validated against all members.
- Owner-to-Child is `409 Member.IsOwner` and changes nothing.
- Omitting `kind`/`currency` on `PUT` keeps the current value; invalid values are 400.
- Migration backfills existing rows (`Adult`, `SEK`).

---

### Task 1: Domain

- [ ] `MemberKind`, `Member.Kind`, optional kind on `Create`/`CreateLinked`, `SetKind` (owner guard); tests in `MemberTests`.
- [ ] `Household.Currency`, `DefaultCurrency`, `Create(name, currency)`, `ChangeCurrency`; tests in `HouseholdTests`.
- [ ] Run `dotnet test src/LifePuzzle.UnitTests --filter "MemberTests|HouseholdTests"`; commit.

### Task 2: Contracts, application, persistence

- [ ] Contracts: `kind` on the member requests and response, `currency` on the household requests and response, with XML docs.
- [ ] Mappings, create/update member and household services, `IMemberRepository.GetAdultIdsAsync`, `CreateMonthService` default.
- [ ] EF configuration and migration `AddMemberKindAndHouseholdCurrency`.
- [ ] Update and add unit tests; run `dotnet test src/LifePuzzle.UnitTests`; commit.

### Task 3: Integration tests and README

- [ ] Integration tests for members, households, months and the OpenAPI contract.
- [ ] README: Domain, endpoint table, Invitations bullet.
- [ ] Run `dotnet test src/LifePuzzle.UnitTests` and `dotnet test src/LifePuzzle.IntegrationTests`; commit.
