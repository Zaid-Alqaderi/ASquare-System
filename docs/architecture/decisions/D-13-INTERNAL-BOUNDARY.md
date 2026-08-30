---
title: "D-13 — Separate public and internal submission boundary"
status: "Locked target architecture — identity product and network shape locked by D-16; live tenant/domain evidence remains gated; implementation not started"
id: D-13
---

# D-13: Separate public/internal deployment boundary for submissions

## Status

Locked target architecture for Checkpoint 10A documentation. Implementation has not started. Checkpoint 12A selects the identity product and initial network shape in [`D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md`](D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md) and the launch roles/transitions in [`D-18-INTERNAL-WORKFLOW-PERMISSIONS.md`](D-18-INTERNAL-WORKFLOW-PERMISSIONS.md). Live tenant, domain, license, and private-endpoint evidence remain **live verification gates**. The internal authentication/authorization **control** is non-waivable before public submission enablement.

## Context

D-02 already locks separate public web/API and future private operations deployments. D-03 forbids public accounts, employee auth, RBAC, admin/reviewer endpoints, and public submission lookup on the public product. Owner-approved submission intake cannot be enabled safely without a minimum authenticated reviewer inbox for PII and clean-file download.

## Decision

1. Build a separate deployable internal portal and separate internal API Host for submission review.
2. The internal system must not be a hidden route in the public Next.js app, an `/admin` controller on the public API deployment, obscure-URL-only protection, or a browser-direct PostgreSQL/Blob integration.
3. The internal API may share Submissions application/domain projects and PostgreSQL while remaining a distinct Host, deployment, authentication boundary, origin, and authorization surface.
4. Minimum capabilities before public submission enablement: employee authentication; launch application roles defined by **D-18** (`CareerReviewer`, `CareerDecisionManager`, `ServiceRequestReviewer`, `ServiceRequestDecisionManager`, `SubmissionAuditor`, `PrivacyOperator`); Department scope via mapped `(groupObjectId, applicationRole, departmentId)` tuples; career and service-request inboxes; submission detail; clean-file download; **authorized status transitions**; concrete append-only status-history tables with **D-18** target actor fields; **`workflow_version` / `expectedVersion` concurrency**; **immutable reviewer identity** (Entra tenant ID, object ID, authorizing role, scope-group ID, Department ID); **audit events**. A list-only inbox without transitions, actor identity, and audit is not sufficient. The Checkpoint 10A sketch names `CareersReviewer`, `DepartmentReviewer`, and `Administrator` are superseded for launch application roles by **D-18**; there is no super-admin application role.
5. Public Career Applications and Service Requests remain behind separate production enablement switches and stay disabled until that minimum inbox exists.
6. Microsoft Entra ID is the selected identity product (**D-16**), requiring Entra ID P1 or Microsoft 365 Business Premium for every internal-portal user. Live GoDaddy-managed tenant, licensing, admin capability, and domain remain verification gates. Authenticated internal access with enforced RBAC and Department scope is non-waivable. Entra Free / security defaults are not a production fallback.
7. Do not invent tenant IDs, domains, employee accounts, IP allowlists, VPN configuration, Azure network ranges, or production URLs in documentation or code until verified and approved. Hostname pattern `portal.<company-domain>` is locked; the company domain is a live verification gate.
8. D-03 remains fully in force for the public API: no employee auth, RBAC, admin/reviewer endpoints, or submission lookup on the public deployment.
9. Non-waivable production prerequisites for enablement are listed in [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §14 and cannot be bypassed by residual-risk language.

## Consequences

- Public and internal contracts must be documented in separate documents or clearly separated trust-boundary sections.
- Staff notification emails may include only a reference code and authenticated internal-system link, and only after submission-level Clean / business `Submitted`.
- Broader CMS/operations features remain out of the minimum inbox scope.
- Implementation of public POST enablement is blocked on this boundary plus the non-waivable gates in submission requirements and **D-15** through **D-18**.
- HTTPS internet access for authorized remote staff is permitted initially; data-plane PostgreSQL and Blob remain private (**D-16**).
