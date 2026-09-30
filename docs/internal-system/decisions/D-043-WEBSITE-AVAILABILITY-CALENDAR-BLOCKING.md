# D-043 — Public meeting availability is blocked by internal Calendar meetings

- Status: **Accepted / owner-directed** (Website meeting times integration, task 4)
- Date: 2026-09-30
- Owner: Calendar (contract owner), Website.Submissions (consumer)
- Related: [D-009](D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md), [D-010](D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) (MD-20 contract pattern), [D-026](D-026-WEBSITE-SOT-IN-INTERNAL-DATABASE.md), [D-039](D-039-WEBSITE-MAIN-PANEL.md)

## Context

D-039 made `website_settings` the one global schedule for public meeting bookings, and the System the only place that computes free
slots. The public website (Express BFF on `feature/monorepo-bff-foundation`) proxies `/api/v1/meeting-bookings/*` to the System, so it
keeps no schedule of its own. A slot was still offered while staff were already in an internal meeting, because Calendar entries were
never consulted.

## Decision

1. **Calendar owns a narrow read contract** `ICalendarBusyTimeReader` in `Calendar.Application`. Central Persistence implements it
   (`DatabaseCalendarBusyTimeReader`), as with `ICalendarMeetingDetailsParentAccess`. Website.Submissions Infrastructure may reference
   `Calendar.Application` for this contract only and never maps or queries `calendar_entries` itself.
2. **What blocks a public slot:** a timed entry (`is_all_day = false`) with `status = 'Scheduled'` whose type is `DepartmentMeeting`,
   `ClientMeeting` or `OnSiteMeeting`, and whose `[starts_at, ends_at)` overlaps the slot's instant range. Ranges are half-open: back-to-back
   entries do not overlap.
3. **What does not block:** all-day entries (`EventDate`, `Project`), and `Cancelled` or `Archived` entries.
4. **Privacy:** the contract returns only start/end instants, never ids, titles, types, departments or participants. The public API still
   answers only `available: true|false` per slot, so hidden client meetings cannot leak through the website.
5. **Where it applies:** the same rule decides `GET /availability`, `GET /available-dates`, `POST /api/v1/meeting-bookings` and the meeting
   attached to a service request. A slot on a Calendar meeting is answered `409 ASQ-SLOT-UNAVAILABLE`.
6. **Booking horizon is enforced on writes too.** A booking or service-request meeting beyond `booking_horizon_days` is rejected (400), not
   only hidden from the listing.
7. **Time zone:** the availability response carries the schedule's `timeZoneId` (additive) so the website labels times in the business zone.

## Consequences

- No migration: the existing `ix_calendar_entries_timed_range` index serves the query.
- **Known limit:** the database exclusion constraint `ex_meeting_bookings_no_overlap` only covers booking against booking. A Calendar entry
  created at the same moment as a public booking is not serialized against it; staff see the booking in the review screen and resolve it.
- Calendar changes (create, reschedule, cancel) apply to public availability immediately, because availability is computed per request.
