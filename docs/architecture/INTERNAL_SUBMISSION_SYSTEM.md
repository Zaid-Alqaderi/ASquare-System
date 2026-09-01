---
title: "Internal Submission System"
version: "12A"
status: "Website inbox/workflow API and Internal proxy implemented; identity/provider gates remain fail-closed"
scope: "Separate authenticated internal submission inbox and internal API"
authority: "Authoritative for the internal submission trust boundary; public rules remain in SUBMISSION_REQUIREMENTS.md; launch roles and transitions in D-18"
---

# Internal Submission System

> **Superseded integration shape:** The historical text below permitted shared
> modules and PostgreSQL. Owner decision **INT-03/INT-18** now requires independent
> backends and databases connected only through authenticated HTTPS APIs. Use
> [`../WEBSITE_BACKEND_INTEGRATION.md`](../WEBSITE_BACKEND_INTEGRATION.md) for new
> internal-system implementation work. Historical public submission controls in
> this document remain applicable to the Website Backend.

> **Current product-role baseline (INT-19):** The supplied 2026-09-01
> requirements supersede the D-18 reviewer/decision-manager launch matrix for
> this project. CEO and the five Administration Committee members may read
> submissions; only the CEO may mutate status/approval, assign, or add notes.
> The D-18 text below is retained as upstream provenance and must not be copied
> into new Internal API routes.

Target architecture for the separate authenticated internal portal and API that review career applications and service requests. The Website API now exposes the protected versioned inbox/workflow contract; the independent Internal Backend consumes Website-owned data over authenticated HTTPS and keeps no local submission copy.

> **Current status.** The Website working branch exposes protected management routes for content, careers, services, and submissions. The Internal Backend proxies those routes with typed workload-authenticated clients; submission reads remain Clean-only and transitions are CEO-only. The separate `/internal` portal is available for Chat and Website public reads, while Entra/provider production evidence remains gated.
>
> **Public submissions remain disabled** until staging proves the implemented minimum secure internal inbox and the remaining non-waivable provider/identity/privacy gates ([`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §14). The inbox includes authorized status transitions, immutable reviewer identity, append-only history, Clean-only access, and audit (**D-13**, **D-18**). A list-only inbox is not sufficient.
>
> Public submission rules: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md).
> Boundary decision: [`decisions/D-13-INTERNAL-BOUNDARY.md`](decisions/D-13-INTERNAL-BOUNDARY.md).
> Identity/network: [`decisions/D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md`](decisions/D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md).
> Roles/transitions: [`decisions/D-18-INTERNAL-WORKFLOW-PERMISSIONS.md`](decisions/D-18-INTERNAL-WORKFLOW-PERMISSIONS.md).

## 1. Why a separate system exists

D-02 already locks separate public and private operations deployments. Submission review requires employee authentication, role-based authorization, PII access, and clean-file download. Those capabilities must not live on the anonymous public attack surface.

This document elaborates the minimum internal submission inbox required before public submission enablement. It does not implement a full CMS or general operations product.

## 2. What this system must not be

The internal submission system must **not** be:

- A hidden route inside the public Next.js app
- An `/admin` controller inside the public API deployment
- Protected only by an obscure URL
- Connected directly from the browser to PostgreSQL or Blob Storage

Knowing an internal URL must never be sufficient for access.

## 3. Deployment and trust boundary

```mermaid
flowchart TB
    V["Public visitor"] -->|HTTPS| PW["Public Next.js"]
    PW -->|anonymous JSON/multipart| PA["Public ASP.NET Core API"]
    E["Authenticated employee"] -->|HTTPS| IW["Internal portal"]
    IW -->|authenticated API calls| IA["Internal ASP.NET Core API Host"]
    subgraph PublicBoundary["Public trust boundary"]
        PW
        PA
    end
    subgraph InternalBoundary["Internal trust boundary"]
        IW
        IA
    end
    subgraph WebsiteData["Website private data plane"]
        WP[("Website PostgreSQL")]
        WB["Website private Blob containers"]
    end
    subgraph InternalData["Internal private data plane"]
        IP[("Internal PostgreSQL")]
    end
    PA --> WP
    PA --> WB
    IA -->|protected Website API| PA
    IA --> IP
```

Rules:

- Public API and internal API are separate Hosts, deployments, authentication boundaries, origins, and authorization surfaces.
- They do not share source projects, EF entities, migrations, connection strings, or databases. Website-owned records remain authoritative in the Website Backend.
- They must not share the public anonymous auth posture.
- Browser clients never talk directly to PostgreSQL or Blob Storage.
- Clean-file download is mediated by the internal API after authorization and submission-level `Clean` checks.

## 4. Minimum capabilities before public enablement

Required before either public submission switch may be turned on:

| Capability | Purpose |
| ---------- | ------- |
| Employee authentication | Prove reviewer identity via Microsoft Entra ID (**D-16**) |
| `CareerReviewer` / `CareerDecisionManager` | Career inbox and Career transitions per **D-18** |
| `ServiceRequestReviewer` / `ServiceRequestDecisionManager` | Service-request inbox limited to assigned Department(s) per **D-18** |
| `SubmissionAuditor` | Metadata/history/audit only; no download or transitions |
| `PrivacyOperator` | Verified DSR/legal-hold runbook authority; no ordinary workflow |
| Career application inbox | List and open Clean Career submissions that are reviewer-eligible |
| Service-request inbox | List and open Clean service requests that are reviewer-eligible |
| Submission detail | View approved metadata without leaking storage internals unnecessarily |
| Clean-file download | Download only after submission-level Clean, mediated by Internal API |
| Status changes | Apply only the **D-18** launch transitions |
| Append-only status history | Concrete per-aggregate history tables (**already implemented foundation**) |
| Reviewer identity | Persist Entra tenant ID and object ID; display name/email are snapshots |
| Audit events | Security-relevant actions are attributable; denied attempts are telemetry, not business history |

Exact transition permissions, reason codes, and launch exclusions: [`D-18-INTERNAL-WORKFLOW-PERMISSIONS.md`](decisions/D-18-INTERNAL-WORKFLOW-PERMISSIONS.md). Assignment, reopen, administrative correction, and portal deletion are deferred. The Checkpoint 10A sketch roles `CareersReviewer`, `DepartmentReviewer`, and `Administrator` are superseded for launch application roles by **D-18**. There is no super-admin application role.

## 5. Shared code vs separate Host

Permitted sharing is limited to the versioned HTTPS contract and stable scalar
identifiers. No Website application/domain/infrastructure project, EF entity,
migration, PostgreSQL schema, connection string, or Blob storage key is shared.

Required separation:

- Distinct internal Host/process entry point
- Distinct deployment (separate Azure app / compute)
- Distinct authentication middleware and authorization policies
- Distinct public hostname/origin
- Distinct configuration and managed identities as needed

The public Host must continue to exclude employee auth and browser-facing
reviewer routes. Any future Website management endpoints are a Website-team
contract and must be service-to-service only; the public anonymous surface
remains unchanged (D-03).

## 6. Authentication (selected product; live tenant verification)

Selected product (**D-16**):

- The company’s single Microsoft Entra tenant.
- Microsoft Entra ID P1 or Microsoft 365 Business Premium for every internal-portal user.
- Entra Free / security defaults are not a production fallback.

Verify the live GoDaddy-managed tenant, licensing, admin capability, and domain before enablement. Do **not** invent tenant IDs, domains, employee accounts, or production URLs.

Authenticated internal access with enforced RBAC and Department scope is **non-waivable**. Product selection is locked; live evidence is gated; absence of authentication is not an acceptable residual risk. Department scope uses immutable Entra group object IDs mapped as `(groupObjectId, applicationRole, departmentId)` (**D-18**). Direct user-to-role assignment, nested groups, missing/unknown group claims, and group-claim overage fail closed. No Microsoft Graph fallback at launch.

Hostname pattern: `portal.<company-domain>` (exact domain is a live verification gate).

HTTPS internet access is permitted for authorized remote staff. Entra authentication is enforced at the platform boundary. No VPN/private inbound endpoint is required initially for the portal. Data-plane PostgreSQL and Blob remain private. Browsers never contact PostgreSQL or Blob directly. URL knowledge grants no access.

Conditional Access: MFA for every portal user from every location; no office-network MFA bypass; block legacy authentication; phishing-resistant MFA for tenant administrators; report-only then enforce. Session timing is staging-finalized. P2 risk policies are optional.

Emergency access: two cloud-only emergency administrator accounts per **D-16**; no ordinary D-18 workflow roles.

## 7. Authorization (launch matrix; **D-18**)

| Role | Intended scope |
| ---- | -------------- |
| `CareerReviewer` | Scoped Clean Career Applications; `Submitted → UnderReview`; `UnderReview → Shortlisted` |
| `CareerDecisionManager` | Reviewer authority plus Career rejection/acceptance |
| `ServiceRequestReviewer` | Scoped Clean Service Requests; `Submitted → InReview`; `InReview ↔ NeedsInformation` |
| `ServiceRequestDecisionManager` | Reviewer authority plus Service rejection, acceptance, and `Accepted → Closed` only |
| `SubmissionAuditor` | Metadata/history/audit only; no download or transitions |
| `PrivacyOperator` | Verified DSR/legal-hold runbook; no ordinary workflow |

Department scope is granted only through mapped non-nested Entra security groups. Immutable group object IDs are authoritative. The Internal Host uses an environment-specific mapping of `(groupObjectId, applicationRole, departmentId)` (**D-18**). Direct user-to-role assignment, nested groups, missing/unknown group claims, and group-claim overage fail closed. No Graph fallback at launch. Authorization evaluates the exact tuple; never combine every role with every Department independently. Azure/Entra administrator status does not grant business access. `Assigned` is reserved and unreachable. `Rejected` is terminal; only `Accepted → Closed`. Reopen, assignment, administrative correction, and portal deletion are deferred.

## 8. Data and file access rules

- Internal APIs may read submission metadata needed for review.
- File bytes remain in private Blob storage; database stores metadata only.
- Download endpoints must re-check authorization and submission-level `Clean` at request time.
- Infected, pending, and failed-scan submissions are never reviewer-downloadable.
- Internal responses must still avoid unnecessary exposure of raw storage keys in UI where a mediated download suffices.
- Staff notification emails link only into the authenticated internal system after Clean/`Submitted`; they are not an access token.

## 9. Status history

Use concrete tables only:

- `career_application_status_history`
- `service_request_status_history`

Each has a concrete FK to its aggregate. No polymorphic aggregate type/ID pair. Append-only. No cascade that silently destroys required audit history. Security-scan state is distinct. Initial `Submitted` transition is system-authored after Clean; later transitions identify the authenticated actor through the **D-18** columns (`actor_type`, tenant/object/role/scope-group/department IDs, `actor_display_name_snapshot`, `reason_code`, `reason_note`, `operation_id`, `version_before`/`version_after`). Aggregate concurrency uses `workflow_version` / `expectedVersion`. The additive Website workflow migrations supply these fields; do not rewrite `AddSubmissionFoundation`.

Mailbox `NeedsInformation` communication is not imported and cannot reset **D-15** retention clocks or the Service Request 30-day inactivity-alert clock. Career Applications remaining non-terminal 30 calendar days after `submittedAt` alert `CareerDecisionManager` without changing status or the 12-month deletion clock. Service Requests alert `ServiceRequestDecisionManager` after 30 calendar days without a persisted business-status transition; that transition resets only the inactivity-alert clock, not the deletion deadline.

Normative detail: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §7.7 and [`DATA_MODEL.md`](DATA_MODEL.md).

## 10. Relationship to public enablement switches

| Switch | May enable only when |
| ------ | -------------------- |
| Career Applications | All applicable non-waivable prerequisites in [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §14, including this minimum inbox |
| Service Requests | Same, independently of the careers switch |

Switches are independent. Enabling one must not silently enable the other. Non-waivable controls cannot be bypassed by residual-risk language.

## 11. Out of scope for this document

- Full content-management UI for Departments, Portfolio, or Careers publishing
- Applicant-facing accounts or public status lookup
- Automatic ClickUp task creation as source of truth
- Invented production networking or identity topology

Publishing of opportunities and services may continue through controlled seed/data processes until a broader operations product is separately designed.
