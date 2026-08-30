# A Square Internal System Backend — Documentation Index

This directory is the implementation handoff for coding agents working on the A Square internal-system backend.

## Read first

1. [AGENT_GUIDE.md](AGENT_GUIDE.md)
2. [SOURCE_BASELINE.md](SOURCE_BASELINE.md)
3. [PRODUCT_SCOPE.md](PRODUCT_SCOPE.md)
4. [DECISIONS.md](DECISIONS.md)
5. [ARCHITECTURE.md](ARCHITECTURE.md)
6. [SECURE_CODING.md](SECURE_CODING.md)
7. [THREAT_MODEL.md](THREAT_MODEL.md)
8. [WORK_LOG.md](WORK_LOG.md)

Then read the document for the work package being implemented.

## Document map

| Document | Purpose |
| --- | --- |
| [AGENT_GUIDE.md](AGENT_GUIDE.md) | Working rules, source precedence, and required checks |
| [SOURCE_BASELINE.md](SOURCE_BASELINE.md) | Repositories, pinned source snapshot, and existing implementation status |
| [PRODUCT_SCOPE.md](PRODUCT_SCOPE.md) | Features 1–5 and 14, users, journeys, and non-goals |
| [DECISIONS.md](DECISIONS.md) | Locked and provisional decisions for this work |
| [TECH_STACK.md](TECH_STACK.md) | Platform, package policy, and infrastructure assumptions |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Modular-monolith structure, trust boundaries, and dependency rules |
| [RBAC.md](RBAC.md) | Business-role matrix, capability policies, and resource scope |
| [CONTENT_MANAGEMENT.md](CONTENT_MANAGEMENT.md) | Feature 1: website-content authoring and publication |
| [CAREERS.md](CAREERS.md) | Features 2–3: opportunities and career applications |
| [SERVICES.md](SERVICES.md) | Features 4–5: services and service requests |
| [SUBMISSIONS.md](SUBMISSIONS.md) | Shared submission workflow, files, inboxes, and status transitions |
| [CHAT.md](CHAT.md) | Feature 14: direct, department, administration, and general chat |
| [API_CONTRACTS.md](API_CONTRACTS.md) | Internal API route and protocol contracts |
| [DATA_MODEL.md](DATA_MODEL.md) | Existing and required persistence model |
| [SECURITY_AND_PRIVACY.md](SECURITY_AND_PRIVACY.md) | PII, quarantine, auditing, retention, and safe defaults |
| [SECURE_CODING.md](SECURE_CODING.md) | Secure engineering practices and common failure modes |
| [THREAT_MODEL.md](THREAT_MODEL.md) | Assets, attackers, trust boundaries, and abuse cases |
| [CODE_REVIEW_CHECKLIST.md](CODE_REVIEW_CHECKLIST.md) | Required secure review checklist for every implementation PR |
| [TESTING.md](TESTING.md) | Required test layers, behavior matrix, and verification commands |
| [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md) | Ordered work packages and completion gates |
| [WORK_LOG.md](WORK_LOG.md) | Append-only implementation progress, verification, blockers, and handoffs |
| [OPEN_QUESTIONS.md](OPEN_QUESTIONS.md) | External inputs still required before production enablement |

## Source-of-truth order

When documents disagree, use this order:

1. Explicit user decisions captured in this directory.
2. Locked upstream architecture decisions identified in [SOURCE_BASELINE.md](SOURCE_BASELINE.md).
3. Existing behavior at the pinned upstream source snapshot.
4. Provisional defaults in this directory.
5. Historical code in this repository.

Do not silently resolve a conflict in code. Update the applicable decision document first.

## Current state

WP0 is complete on `ghaith`: this repository now contains the canonical public
backend imported from the pinned `ASquare-Main-Website` snapshot. Public contracts
and production-disabled submission switches are preserved. Internal feature work
starts with WP1; see [SOURCE_BASELINE.md](SOURCE_BASELINE.md) and
[WORK_LOG.md](WORK_LOG.md).
