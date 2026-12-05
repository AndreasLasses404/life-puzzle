# Month status, copy-previous-month and own-entry restriction — design

Date: 2026-12-05

## Intent

The client works out each household's to-dos from month data: is this month's budget filled in, have the
payments been made, is it time to start next month? It also lets several members fill in the same month, and each
should only be able to touch their own numbers. Today a month has no state, creating the next month means
re-typing everything, and any member can edit anyone's incomes and expenses.

## Goals / non-goals

- Goal: a month carries a status — `New`, `Open`, `Settled`. Settling marks all the month's payments as done and
  locks the month.
- Goal: create next month by copying the latest one (food budget, participants, incomes, expenses).
- Goal: members write only their own incomes and expenses; the owner also writes those of unlinked members.
- Non-goal: storing settlements, or recording individual transfers or food-account payments as paid. Settlement
  stays computed on every read (`SettlementCalculator`, `MonthSettlementLoader`).
- Non-goal: settling or creating months automatically from the calendar, copying from any month other than the
  latest, choosing the target month of a copy, a Home/to-do endpoint, realtime notifications, changes to who may
  create/update/delete months, grocery lists, members or invitations.

## Decisions (the brainstorm's answers)

- **Q1 — status values.** Stored as `New`, `Open` or `Settled`. Every new month, plain or copied, starts `New`. The
  first successful edit of the month, or of one of its incomes or expenses, moves it to `Open`. Existing months are
  migrated as `Open`.
- **Q2 — paid transfers.** Not stored. `Settled` means every payment of the month (food-account shares and the
  transfers between members) is done. A settled month is locked until it is reopened.
- **Q3 — who and how.** Any member may settle and reopen, through `PUT /months/{monthId}/status`. Creating the next
  month takes no body: it is the calendar month after the latest month.
- **Q4 — what a copy contains.** Food budget, participant ids, and a copy of every income and expense.
- **Q5 — entry ownership.** Members write only their own entries. The owner may also write entries of unlinked
  members, but not of other linked members.

## Approaches considered

- **Status: stored column (chosen)** vs. derived from entries/timestamps. Derived state cannot express "settled" and
  breaks as soon as an edit is undone; a column is explicit and cheap.
- **Settle: a status endpoint (chosen)** vs. `POST …/settle` and `POST …/reopen` verbs. One resource-style endpoint
  with a validated body keeps one service for both directions.
- **Copy: `POST /months/next` (chosen)** vs. `POST /months` with a `copyFrom` field. The task fixes the target month
  and source, so a body-less action is the smaller contract and cannot be misused to copy from old months.
- **Ownership check: one shared `EntryWriteAccess` helper (chosen)** vs. repeating the rule in three services or a
  policy in the Api layer. The rule needs the repositories and the caller, so it belongs in Application, and the
  helper keeps the three services identical on it.

## Design

### Domain

- `MonthStatus { New, Open, Settled }`.
- `Month` gains `Status`, `SettledAtUtc` (nullable) and `CopiedFromMonthId` (nullable). `Month.Create` sets `New`;
  an optional `copiedFromMonthId` records the source.
- Status changes go only through domain methods: `MarkEdited()` (New → Open, otherwise no change), `Settle(now)`
  (sets `Settled` and `SettledAtUtc`; no change if already settled), `Reopen()` (New or Settled → Open and clears
  `SettledAtUtc`; no change if already Open).
- `Update` and `MarkEdited` throw `DomainException` on a settled month. The services check `IsSettled` first and
  return `Month.Settled`, so the exception stays a programming-error guard.

### Persistence

- Migration `AddMonthStatusAndCopy`: `Status` (text, `varchar(20)`; existing rows get `Open`, no database default
  afterwards), `SettledAtUtc` (`timestamptz`, null) and `CopiedFromMonthId` (`uuid`, null) with an index and a foreign
  key to `Months` with `ON DELETE SET NULL`, so deleting the source neither cascades to nor is blocked by its copies.
- `IMonthRepository.GetLatestAsync(householdId)` — latest by year, then month, untracked.

### Application and API

- `MonthResponse` and `MonthDetailResponse` gain `status` (string), `settledAtUtc` and `copiedFromMonthId`; every
  endpoint returns them through `MonthMapping`.
- `PUT /months/{monthId}/status` — `SetMonthStatusService`, body `{ "status": "Open" | "Settled" }` validated with
  `[Required]` and `[AllowedValues]` (so `New` and unknown values are `400`); the service also rejects anything else.
  `200` with `MonthResponse`; unknown month `404`; repeating the current status succeeds without changes.
- `POST /months/next` — `CreateNextMonthService`, no body. Latest month → next calendar month (December rolls over to
  January). `201` with `Location` → `GetMonthById` and a `MonthResponse` with status `New` and `copiedFromMonthId`.
  `409 Month.NoPreviousMonth` when the household has no months; `400` when the next month would be after 2100-12. The
  month and its copied entries are saved in one unit of work; a lost race on the unique (household, year, month)
  index is caught as `PersistenceConflictException` and returned as `409 Month.AlreadyExists`.
- `PUT` and `DELETE /months/{monthId}` and the entry writes return `409 Month.Settled` while the month is settled.
  Successful month `PUT` and entry create/update/delete call `month.MarkEdited()`; the entry repository's save also
  persists the month because both repositories share the scoped `DbContext`.
- Entry ownership: `EntryWriteAccess.CheckAsync(householdId, entryMemberId)` allows the caller's own member, or the
  owner for a member who exists in the household and is unlinked; otherwise `403 Entry.NotYourEntry`. Update checks
  both the entry's current member and the requested member. A missing membership is `404`.
- Check order for entry writes: `404` (month, then entry) → `403` → `409 Month.Settled` → participant validation.
- Reads (including the settlement of a settled month) are unchanged.

### Documentation

README: endpoint table (status, `/months/next`, the lock), access table (own entries plus the owner for unlinked
members), the Domain section and the settlement paragraph (Settled means the month's transfers are done).

## Testing

- Unit: `MonthTests` (status transitions, lock), `EntryWriteAccessTests`, and tests for the new and changed
  services (`SetMonthStatus`, `CreateNextMonth`, `UpdateMonth`, `DeleteMonth`, `Create/Update/DeleteMonthEntry`).
- Integration: status transitions via every edit endpoint, settle/reopen, the Settled lock on every write, unchanged
  reads on a settled month, `/months/next` (copy, rollover, latest-by-year-then-month, any status, errors, races,
  source deletion), the ownership matrix for owner, member, linked and unlinked members, and the OpenAPI contract.
