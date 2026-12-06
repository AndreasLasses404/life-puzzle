# Household schedule events — design

Date: 2026-12-06

## Intent

The frontend gets Day/Week/Month "Schedule" views. Household members need to put things in a shared calendar —
for one member or for the whole household, timed or all-day, optionally repeating every week — and read every
occurrence in a date range, filtered by member. Nothing like this exists yet.

## Goals / non-goals

- Goal: create, read, replace and delete schedule events under `/api/households/{householdId}/schedule-events`.
- Goal: `GET /schedule-events?from&to[&memberId…]` returns the *occurrences* overlapping a date range, ordered and
  paged, with recurring events already expanded.
- Goal: weekly repeats on chosen weekdays with an optional inclusive end date.
- Non-goal: external calendar sync (CalDAV, Google, iPhone/Android), calendar-source lists, "Synced N min ago" and any
  background job.
- Non-goal: time zones (no household or event time zone, no UTC conversion), recurrence beyond weekly, per-occurrence
  exceptions or edits, events for a subset of members, SignalR/realtime, reminders, locations, notes, colours,
  categories, frontend work, and any behaviour change of existing features apart from member/household deletion
  cascading to events.

## Decisions (the brainstorm's answers)

- **Q1 — recurrence.** Weekly only: `repeatDays` is a set of weekdays plus an optional inclusive `repeatUntil` date.
  An occurrence exists on every date ≥ the start's date whose weekday is in the set and ≤ `repeatUntil`, at the
  start's time of day with the same duration. The start's weekday must be in the set, and an occurrence lasts at
  most 24 hours (so an occurrence overlaps at most the day it starts and the next one). There are no exceptions:
  edit and delete always apply to the whole series. Empty `repeatDays` means a one-off event.
- **Q2 — time zones.** `start` and `end` are floating wall-clock local date-times (`2026-12-06T08:00:00`), stored as
  `timestamp without time zone`. No time zone is stored anywhere and no UTC conversion happens, so a weekly 08:00
  event stays at 08:00 across a daylight-saving change. A value carrying an offset or `Z` is `400`. A household time
  zone comes with the calendar-sync step.
- **Q3 — all-day.** `isAllDay: true` with `start` and `end` at 00:00:00 and an exclusive end: one day on 6 Dec is
  `2026-12-06T00:00` → `2026-12-07T00:00`. Multi-day one-off all-day events are allowed; repeating ones are limited
  to 24 hours like every recurring event.
- **Q4 — member scope.** An event is for exactly one member (`memberId`) or the whole household (`memberId: null`).
  The list filter takes repeated `memberId` query values and always includes household-wide events.
- **Q5 — permissions and member deletion.** Any household member (owner or not) may create, update and delete any
  event. `createdByMemberId` records the caller's member on create and never changes. Deleting the member an event is
  for deletes their events (FK cascade); deleting a member who created events sets `createdByMemberId` to null.
  Deleting a household deletes its events. Schedule events never make `DELETE /members/{id}` return `409`.
- **Q6 — realtime.** No SignalR notifications for schedule events in this task.
- **Q7 — limits.** `from`/`to` are required inclusive dates at most 62 days apart (`to - from ≤ 61`), `to ≥ from`.
  Years 2000–2100 (as `Month.MinYear/MaxYear`) for `start`, `end`, `repeatUntil`, `from` and `to`. Title required,
  at most 200 characters.

## Approaches considered

- **Recurrence: expand at read time (chosen)** vs. materialising occurrence rows. Series are edited and deleted as a
  whole and the 62-day cap bounds expansion to about 63 occurrences per series, so one row per event and a pure
  expander is simpler and cannot get out of sync.
- **Time: `DateTime` with `Kind.Unspecified` (chosen)** vs. `DateOnly` + `TimeOnly` columns. A single
  `timestamp without time zone` column keeps range comparisons in SQL trivial. Npgsql refuses `Kind=Utc` for such a
  column and System.Text.Json yields `Utc` for `…Z` and `Local` for `+01:00`, so the service rejects anything that
  is not `Unspecified` with a validation error (a clean `400`, not a `500`).
- **`RepeatDays` storage: bit-flags `int` (chosen)** vs. a Postgres `int[]`/`text[]`. Bit `1 << (int)DayOfWeek` in an
  `integer` column (`0` = one-off) is provider-neutral, trivially indexable/filterable (`RepeatDaysMask = 0`) and
  needs no value comparer. The entity exposes it as `RepeatDays` (a list of `DayOfWeek`, Monday first).
- **Weekday on the wire: string names (chosen)** — `"Monday"` — like the other enums (`role`, `status`). The
  contract carries `string[]`; the service parses (exact names, no numbers) and reports unknown values and
  duplicates as `400`.
- **Validation: service rules returning `Error.Validation` (chosen)** vs. letting `DomainException` surface.
  `DomainException` is not mapped to `400`, so every client-triggerable rule lives in `ScheduleEventRules` and the
  member check in the services; the domain guards stay as programming-error checks (as the Month status work did).
- **Range query: one SQL query for candidates, expansion in Application/Domain (chosen)** vs. expanding in SQL.
  Candidate predicate: member filter, and either a one-off with `Start < rangeEnd && End > rangeStart` or a recurring
  event with `Start < rangeEnd && (RepeatUntil is null || RepeatUntil ≥ from − 1 day)`. The 24 h cap makes `from − 1`
  sufficient.

## Design

### Domain

- `ScheduleEvent : AuditableEntity` in `Domain/Schedule/`: `HouseholdId`, `Title` (≤200), `MemberId?`,
  `CreatedByMemberId?`, `Start`, `End`, `IsAllDay`, `RepeatDays` (+ persisted `RepeatDaysMask`), `RepeatUntil?`.
  `Create(...)` and `Update(...)` (full replace, never touches `CreatedByMemberId`) enforce the invariants with
  `DomainException`: title, `Unspecified` kinds, years, `End > Start`, all-day midnights, ≤24 h and start weekday for
  repeats, `RepeatUntil` only with repeats and not before `Start`'s date.
- `ScheduleOccurrence` (record) and `ScheduleOccurrenceExpander.Expand(event, rangeStart, rangeEnd)` — pure and
  unit-tested. One-offs: the event itself if it overlaps `[rangeStart, rangeEnd)`. Recurring: for each date from
  `max(Start.Date, rangeStart.Date − 1)` to `rangeEnd.Date`, not after `RepeatUntil`, with weekday in the set, an
  occurrence at `date + Start.TimeOfDay` lasting `End − Start`, kept when `occStart < rangeEnd && occEnd > rangeStart`.
  `DateTime` arithmetic has no time zone, hence no daylight-saving shifts.

### Persistence

- Table `ScheduleEvents`: `Title varchar(200)`, `Start`/`End` `timestamp without time zone`, `IsAllDay`,
  `RepeatDaysMask integer`, `RepeatUntil date`, audit columns. FKs: `HouseholdId → Households` (cascade),
  `MemberId → Members` (cascade), `CreatedByMemberId → Members` (set null). Index `(HouseholdId, Start)` for the
  range query. Migration `AddScheduleEvents`.
- `IScheduleEventRepository`: `GetAsync(householdId, id)` (tracked), `GetCandidatesAsync(householdId, rangeStart,
  rangeEnd, memberIds)` (untracked, the predicate above), `Add`, `Remove`, `SaveChangesAsync`.
- Deleting a member or household is pure database cascade: the repositories load no events, so nothing tracked
  conflicts with it.

### Application and API

- `CreateScheduleEventService` (`POST`, `201` + `Location` → `GetScheduleEventById`), `UpdateScheduleEventService`
  (`PUT`, `200`), `DeleteScheduleEventService` (`204`), `GetScheduleEventByIdQuery`, `GetScheduleEventsQuery`.
  Errors: `ScheduleEvent.NotFound` (`404`), and `400`s `ScheduleEvent.Invalid` (body rules), `ScheduleEvent.InvalidMember`
  (`memberId` not in the household) and `ScheduleEvent.InvalidRange` (`from`/`to`).
- `ScheduleEventRules.Validate` checks (all `400`): non-`Unspecified` kind; years 2000–2100; `end ≤ start`; all-day
  not at midnight; unknown or duplicate weekday names; with repeats: more than 24 h or start weekday missing;
  `repeatUntil` without repeats, before `start`'s date or out of years. The services additionally require `memberId`
  to belong to the household (like `ParticipantRules`) and look up the caller's member via `GetMembershipAsync`
  (missing → `HouseholdErrors.NotFound`, as in `EntryWriteAccess`).
- `GetScheduleEventsQuery`: validates `from`/`to`, loads candidates, expands, orders by `start`, `end`, `title`,
  `scheduleEventId` and pages the list in memory (`page`, `pageSize` 20/max 100) with the right `totalCount`.
- `ScheduleEventResponse` (`id`, `householdId`, `title`, `memberId?`, `createdByMemberId?`, `start`, `end`,
  `isAllDay`, `repeatDays`, `repeatUntil?`, `createdAtUtc`, `updatedAtUtc?`) and `ScheduleOccurrenceResponse`
  (`scheduleEventId`, `title`, `memberId?`, `isAllDay`, `start`, `end`, `isRecurring`).
- Endpoints in one `ScheduleEventEndpoints : IEndpoint`, `.RequireHouseholdMember()` (non-member `404`, anonymous
  `401`). `memberId` binds as `Guid[]` from repeated query keys and is documented as an array.

### Documentation

README: Domain section, endpoint rows and the access table (any member may create/update/delete schedule events).
`LifePuzzle.Api.http` gets example requests.

## Testing

- Unit: `ScheduleEventTests` (domain invariants), `ScheduleOccurrenceExpanderTests` (one-off, several weekdays,
  `repeatUntil`, occurrence overlapping `from`, all-day, daylight-saving wall clock), `ScheduleEventRulesTests`, and
  the create/update/get-range service tests with mocked repositories.
- Integration: every endpoint's success path, each `400` rule, `404`s, offset/`Z` input as `400`, the member filter,
  ordering and paging, other households' events, non-member `404` and anonymous `401`, member/household deletion
  behaviour, the migration through the real database, and `OpenApiContractTests` for both response schemas and the
  `memberId` array parameter.
