---
title: "D-14 — Stable public Service slugs"
status: "Locked target architecture — Service slug column and public contract exposure implemented; service-request acceptance remains gated"
id: D-14
---

# D-14: Stable public Service identity via slugs

## Status

Locked target architecture for Checkpoint 10A documentation. Service `slug` is **already implemented** via `AddServiceSlugs` (`20260815221617_AddServiceSlugs`) and exposed on `GET /api/v1/services` and Department Detail embedded services. All eighteen seeded Services have canonical slugs. Deterministic legacy fallback, kebab-case validation, per-Department uniqueness, public Service DTO `slug`, `(id, department_id)` alternate key, and the composite Service/Department FK are implemented. `AddServices` remains historically immutable.

Service-request **acceptance** is implemented by **WP13** with fail-closed production enablement. That slice uses the already-implemented slug and relationship. Service slug implementation is **not** a remaining production gate. Public enablement of Service Requests is gated on Checkpoint 12A production prerequisites (**D-15**–**D-18**), not on a missing slug column.

## Context

Service requests must identify an optional selected Service through a stable public identifier. At the time this record was written, the Service model exposed titles in public read contracts and had no slug column. Titles are mutable display text and internal UUIDs must not appear in public forms. The historical `AddServices` migration must remain immutable. Service requests always carry a required Department selection.

That identifier gap was closed by the incremental `AddServiceSlugs` migration. This record’s original rationale is unchanged; the implementation notes below record current WP11 truth.

## Decision

1. Add a canonical lowercase kebab-case `slug` column to Services in an incremental migration only. **Implemented** by `AddServiceSlugs`. Never rewrite `AddServices` or any other historical migration.
2. Never rewrite `AddServices` or any other historical migration.
3. **Service slug uniqueness is scoped per Department** via unique `(department_id, slug)`. **Implemented.**
4. Expose the public Service slug through the Services list and Department Detail embedded-service contracts. **Implemented.**
5. Service requests identify a selected Service through `departmentSlug` plus optional `serviceSlug`, never by internal database IDs or mutable titles. **WP13** implements `POST /api/v1/service-requests` using this identity. Department is required; Service is optional.
6. The eighteen seeded Services have deterministic, reviewed slug values. **Implemented**, including deterministic legacy fallback.
7. No flat `/services/{slug}` public route is approved. Equivalent service names may legitimately exist in different Departments. The natural future detail route is Department-scoped.
8. Preserve a unique candidate key suitable for `(service.id, service.department_id)`. **Implemented** as `ak_services_id_department_id`.
9. When a Service is selected on a service request, enforce a composite foreign key. **Implemented** on `service_requests`:

   ```text
   service_requests(service_id, department_id)
       → services(id, department_id)
   ```

10. Preserve nullable Service selection. Application validation still checks publication, canonical slugs, and consistency; the composite FK is the database defense for pairing.
11. Case variants, aliases, unpublished values, or mismatched Department/Service pairs are rejected safely. Kebab-case validation is **implemented** at the database CHECK.

## Consequences

- Public catalogs continue to return `departmentSlug` with each service; uniqueness is not global.
- Service slug schema, seed, public DTOs, alternate key, and composite FK are **not** remaining production gates.
- **WP13** implements Service Request public acceptance fail-closed, using the already-implemented slug and relationship. Production enablement remains gated on **D-18** launch verification and the non-waivable prerequisites in [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §14.
- Normative submission rules: [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md).
