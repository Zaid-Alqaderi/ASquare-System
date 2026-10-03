# D-036 — Public-Site UI Placement and Submissions Review

- Status: **Accepted / owner-ratified**
- Date: 2026-09-25
- Owner: Website.Submissions / Website.Cms
- Related: [D-026](D-026-WEBSITE-SOT-IN-INTERNAL-DATABASE.md), [D-027](D-027-WEBSITE-MODULE-OWNERSHIP-REFACTOR.md), [D-031](D-031-WEBSITE-CMS-RATIFICATION.md), [D-032](D-032-WEBSITE-SUBMISSIONS-RATIFICATION.md)
- Decision label in the Phase 0 brief: **D6**

## Context

`PUBLIC_SITE_RECONCILIATION.md` and `features/01–05` still carry an open status conflict over where the website's persistence lives, plus a stray "tell cusror" line. The internal app has its own copies of the public forms (`features/service-request`, `features/contact`, `shared/components/MeetingBooking`). Public submissions have no review path: only intake `POST` endpoints exist, and there is no internal list, get or transition endpoint (Phase 0: launch item "Submissions review screen" is **Missing** on both sides).

## Decision

| Question | Decision |
|---|---|
| Where is public content edited at launch? | In the **public site's CMS inspector**, through `/api/v1/cms/*` (drafts and publish). An internal Cms UI comes after launch. |
| Where do the public forms live (service request, contact, meeting booking, career apply)? | On the **public website only**. `features/service-request`, `features/contact` and `shared/components/MeetingBooking` are deleted from the internal app. |
| How are submissions reviewed at launch? | Through an **internal review screen, pre-launch.** Administration Committee members can list and view career applications, service requests and meeting bookings. Under D-049, active global Administration can also list/view/change status for Career Applications and Service Requests. Meeting Booking status remains CEO-only. Each transition writes the status-history row and a shared audit event. Email notification goes through the outbox. |
| What does the `PUBLIC_SITE_RECONCILIATION.md` status conflict resolve to? | **Closed** for persistence source of truth (D-026). The index and `features/01–05` are updated and the stray "tell cusror" line is removed. |

## Consequences

- New backend: an internal review API in Website.Submissions (list, get, transition) with Administration Committee read authorization and CEO-only writes, amended by D-049 so active global Administration can fully manage Career Applications and Service Requests. Meeting Booking authorization is unchanged.
- New frontend: the review screen in the internal app. The internal `features/service-request`, `features/contact` and `MeetingBooking` code is removed.
- Transitions enqueue e-mail through `notification_outbox` and use the shared audit writer (D-034).
- The public site remains the only submitter; the internal app never posts public intake.

## Implementing phase

**Pre-launch** (review API, review screen, deletion of the duplicated forms). The internal Cms UI is **post-launch**.

## Docs amended

`docs/internal-system/PUBLIC_SITE_RECONCILIATION.md`, `features/01–05` (status text), `docs/internal-system/README.md`.
