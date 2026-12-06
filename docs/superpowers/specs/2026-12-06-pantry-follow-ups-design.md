# Pantry follow-ups: expiring soon, storage places, frozen-on — design

Date: 2026-12-06

## Intent

The frontend builds the Pantry tabs (Fridge / Freezer / Cupboard) and the Home "N alerts" / "Needs attention" panel
from the pantry API. Today the API only knows low stock (`isLowStock`, `?lowStock=true`), a free-text `location`
and a `bestBefore` date, so the client cannot show "Expires tomorrow", cannot list what is about to expire, cannot
count alerts in one request and cannot group by place.

## Goals / non-goals

- Goal: every pantry item reports `daysUntilExpiry` and `isExpiringSoon`; the list can be filtered with
  `expiringSoon=true` and `needsAttention=true` (low stock OR expiring soon).
- Goal: `storagePlace` (`Fridge`, `Freezer`, `Cupboard` or null) replaces the free-text `location`, filterable with
  `storagePlace=`.
- Goal: an optional `frozenOn` date, allowed only for Freezer items.
- Non-goal: barcode scanning or product lookup (the scan button needs no API work).
- Non-goal: a per-household expiry window or time zone, a client-supplied "today", background or push alerts
  (expiry status changes as days pass without any event, so clients refetch), extra or user-defined storage places,
  automatically setting or clearing `frozenOn` when the place changes, and any change to adjustments, low-stock
  imports, put-aways or grocery links beyond building the extended `PantryItemResponse`.

## Decisions (the brainstorm's answers)

- **Q1 — expiring soon.** `BestBefore` is set and on or before `today + 3 days`; already-expired items count. The
  3 is one named constant, `PantryItem.ExpiringSoonDays`. Every response also carries `daysUntilExpiry`
  (`BestBefore − today` in days: null without a date, 0 today, 1 tomorrow, negative when past).
- **Q2 — today.** The UTC date of the injected `TimeProvider`. No household time zone; the client sends nothing.
  `BestBefore` is already a `DateOnly`, so no time-of-day or zone handling is needed.
- **Q3 — Home alerts.** `?needsAttention=true` returns each item that is low on stock or expiring soon exactly once
  (one OR predicate, not two queries), `totalCount` = the alert count. Order: expiring-soon items first by
  `BestBefore`, then the remaining low-stock items by `Name`, `Id` as final tiebreaker. All list filters
  (`lowStock`, `expiringSoon`, `needsAttention`, `storagePlace`) combine with AND. Without `needsAttention` the
  order stays `Name`, `Id`.
- **Q4 — storage place.** `StoragePlace?` domain enum stored as string (`HasConversion<string>().HasMaxLength(20)`,
  like `Month.Status`), sent as string in contracts with the allowed values in the XML doc. Requests validate with
  `[AllowedValues("Fridge", "Freezer", "Cupboard", null)]`; anything else is 400. `Location` is removed from the
  entity, contracts, EF configuration and database. The migration maps existing rows whose trimmed `Location`
  equals fridge/freezer/cupboard (ignoring case) and sets all others to null. Put-aways and low-stock imports never
  create pantry items, so only pantry create/update take a place.
- **Q5 — frozen-on.** `DateOnly? FrozenOn` on the entity, both request DTOs and the response. A non-null value with
  a place other than Freezer (including none) is rejected by `PantryItem.Update` with a `DomainException`. The API
  has no global `DomainException` → 400 mapping (an unhandled one would be a 500), so both request DTOs also
  implement `IValidatableObject` with the same rule and the endpoints return a 400 validation problem; the domain
  check stays as the guard for every other write path. Any date, including a future one, is fine for Freezer; null is
  always fine. Never set or cleared automatically.
- **Q6 — barcode.** No API work.

## Approaches considered

- **Expiry flag: computed on read (chosen)** vs. a stored flag. A stored flag goes stale as days pass and would
  need a background job; computing from `BestBefore` and today is exact and cheap.
- **Day maths on the entity (chosen)**: `PantryItem.DaysUntilExpiry(DateOnly today)` and
  `IsExpiringSoon(DateOnly today)` hold the rule in one place and are unit-testable without mocks; the repository
  gets the cutoff `today + ExpiringSoonDays` as a parameter and mirrors the rule as an `Expression`, next to the
  existing `IsLowStock` one. The clock is never read inside an EF expression.
- **Place: enum (chosen)** vs. a lookup table or free text with a check constraint. The set is fixed and tiny; an
  enum string column matches `MonthStatus` and keeps the filter a simple equality.
- **Place validation: `[AllowedValues]` on request DTOs (chosen)** vs. parsing in the service. It is the same
  mechanism as `SetMonthStatusRequest`. For the list filter the endpoint binds a `StoragePlace?` query enum, so an
  unparsable value is 400.
- **Repository filter: a `PantryItemFilter` record (chosen)** vs. more bool parameters. Four filters plus the
  cutoff do not fit a positional signature.

## Design

### Domain

- `StoragePlace { Fridge, Freezer, Cupboard }`.
- `PantryItem`: `Location` → `StoragePlace? StoragePlace`; new `DateOnly? FrozenOn`; `const int ExpiringSoonDays = 3`;
  `int? DaysUntilExpiry(DateOnly today)`; `bool IsExpiringSoon(DateOnly today)`.
- `Create`/`Update` take `storagePlace` and `frozenOn` instead of `location`; `Update` throws `DomainException`
  when `frozenOn` is set and `storagePlace != Freezer`.

### Contracts

- `PantryItemResponse`: `Location` removed; adds `string? StoragePlace`, `DateOnly? FrozenOn`,
  `int? DaysUntilExpiry`, `bool IsExpiringSoon`. Create/Update requests: `Location` removed; `string? StoragePlace`
  with `[AllowedValues]`, `DateOnly? FrozenOn`. The SignalR events and `PutAwayResponse` reuse the response.

### Application

- `PantryMapping.ToResponse(this PantryItem item, DateOnly today)`. `GetPantryItemByIdQuery`, `GetPantryItemsQuery`,
  `CreatePantryItemService`, `UpdatePantryItemService`, `AdjustPantryItemService` and `PutAwayGroceryListService`
  take `TimeProvider` and pass `DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime)`.
- `GetPantryItemsRequest(HouseholdId, LowStock, ExpiringSoon, NeedsAttention, string? StoragePlace, Paging)`;
  the query parses the place (unknown value → validation `Result`, 400) and builds a
  `PantryItemFilter(LowStock, ExpiringSoon, NeedsAttention, StoragePlace?, ExpiryCutoff)` that it passes to
  `IPantryItemRepository.GetPagedAsync`.
- `ExpiryCutoff` is always `today + ExpiringSoonDays`, computed by the query from the clock; the filter record
  carries it as a parameter so the repository never touches the clock. `ExpiringSoon` and `NeedsAttention` use it.

### Infrastructure

- `PantryItemRepository`: static expressions `IsLowStock` and `IsExpiringSoon(cutoff)`; filters AND together;
  `NeedsAttention` adds `IsLowStock || IsExpiringSoon(cutoff)`, ordered by
  `expiring ? 0 : 1`, then `BestBefore` for expiring rows, then `Name`, `Id`.
- `PantryItemConfiguration`: `StoragePlace` string conversion, max length 20; `FrozenOn` date column; `Location`
  removed.
- Migration `PantryStoragePlaceAndFrozenOn`: `AddColumn StoragePlace` (nullable varchar(20)) and `FrozenOn`
  (nullable date); `Sql`: `UPDATE "PantryItems" SET "StoragePlace" = CASE lower(trim("Location")) WHEN 'fridge' THEN
  'Fridge' WHEN 'freezer' THEN 'Freezer' WHEN 'cupboard' THEN 'Cupboard' ELSE NULL END`; `DropColumn Location`.
  `Down()` re-adds `Location` (varchar(50)), copies `StoragePlace` into it, drops the new columns.

### Api

- `GET …/pantry-items` gains `expiringSoon`, `needsAttention` (bool) and `storagePlace` (bound as a string and parsed by the query, 400 when it is not exactly Fridge, Freezer or Cupboard).

### Docs

- README: Pantry bullet, `pantry-items` endpoint row, realtime note (expiry changes without an event);
  `LifePuzzle.Api.http` examples.

## Testing

- Unit: `PantryItemTests` for `DaysUntilExpiry`/`IsExpiringSoon` (no date, yesterday, today, today+3, today+4),
  storage place and the frozen-on rule (Freezer, other place, none, null); `FixedTimeProvider` in the service
  tests so the six response builders are exercised.
- Integration: `expiringSoon`, `needsAttention` (an item both low and expiring counts once; ordering and
  `totalCount`), `storagePlace` filter and 400 for an unknown value, invalid `storagePlace` body is 400,
  `frozenOn` accepted for Freezer and rejected otherwise, filters combined with AND. The tests run on the real
  clock, so dates are well inside or outside the window (today + 1 vs today + 30).
