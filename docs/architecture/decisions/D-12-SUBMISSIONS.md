---
title: "D-12 — Submissions module ownership and edges"
status: "Locked target architecture — module + foundation persistence started; WP13 implements public-acceptance endpoints fail-closed; workers/inbox remain unimplemented"
id: D-12
---

# D-12: Submissions module ownership and cross-module edges

## Status

Locked target architecture for Checkpoint 10A documentation. Four-layer `Modules/Submissions` and foundation persistence via `AddSubmissionFoundation` exist (**already implemented foundation**). Architecture tests whitelist the approved Infrastructure edges. **WP13** implements public submission acceptance backend routes with fail-closed production enablement. Blob scan-result processing, email/outbox workers, and the internal inbox remain **target but not yet implemented**. Checkpoint 12A locks production policies and selected providers in [`D-15-PRIVACY-RETENTION.md`](D-15-PRIVACY-RETENTION.md), [`D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md`](D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md), [`D-17-SUBMISSION-RUNTIME-CONTROLS.md`](D-17-SUBMISSION-RUNTIME-CONTROLS.md), and [`D-18-INTERNAL-WORKFLOW-PERMISSIONS.md`](D-18-INTERNAL-WORKFLOW-PERMISSIONS.md). Remaining items are live verification and staging-finalized numbers, not architecture incompleteness. See [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §14–§15.

## Context

The public-read baseline owns published Departments, Services, Company Content, Portfolio, and Careers opportunity reads. Career applications, service requests, private files, scanning, outbox notifications, and reviewer workflows are deferred. Owner-approved submission requirements need a coherent module home that does not collapse two different business processes into one polymorphic aggregate.

## Decision

1. Introduce one four-layer module `Modules/Submissions/{Domain,Application,Infrastructure,Api}` (projects, Host composition, and WP13 public-acceptance endpoints exist; workers and inbox remain future work).
2. The module contains two separate business aggregates: `CareerApplication` and `ServiceRequest`.
3. Do not create a universal polymorphic domain aggregate merely to share file-handling concerns.
4. Submissions owns or coordinates: applications, service requests, CV metadata, service-attachment metadata, reference codes, idempotency/fingerprints, security/scan state, concrete business status-history tables (`career_application_status_history`, `service_request_status_history`), notification outbox, public commands, and internal inbox queries/status commands.
5. The only approved cross-module project references for this module are:
   - `Submissions.Infrastructure → Careers.Domain` (opportunity FK mapping and open-opportunity validation)
   - `Submissions.Infrastructure → Departments.Domain` (department/service FK mapping and published-selection validation)
6. Submissions Domain, Application, and Api must not take broader feature-module dependencies.
7. Careers, Departments, Portfolio, and CompanyContent must not reference Submissions.
8. SharedKernel remains deferred; shared file needs are handled with Submissions-local ports/adapters, not a new shared kernel.
9. Persistence composition remains governed by **D-PERSIST**; Submissions registers an `IEntityModelContributor` and uses incremental migrations only.
10. Public submission routes, durable-acceptance/scan timing, idempotency, and enablement gates are specified in [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md); internal review surfaces in [`INTERNAL_SUBMISSION_SYSTEM.md`](../INTERNAL_SUBMISSION_SYSTEM.md) and **D-18**. **WP13** maps the public acceptance endpoints; workers and the internal inbox are not mapped.

## Consequences

- Architecture tests whitelist exactly the two Submissions Infrastructure edges above, in addition to existing Portfolio/Careers edges.
- Notifications/outbox move under Submissions ownership rather than a separate Notifications feature module for launch.
- Older references to a standalone `ServiceRequests` or `Notifications` module as separate launch projects are superseded by this decision for the submission target.
- Foundation projects, persistence, architecture-reference enforcement, and WP13 public-acceptance adapters exist; scan-result workers, internal inbox, and frontend integration remain future slices. Provider **products** are locked by **D-16** and **D-17**; adapters do not mean those providers are live.
