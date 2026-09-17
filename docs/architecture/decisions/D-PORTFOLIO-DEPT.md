---
title: "D-PORTFOLIO-DEPT — Portfolio department ownership edge"
status: Approved
id: D-PORTFOLIO-DEPT
---

# D-PORTFOLIO-DEPT: Portfolio department ownership edge

## Status

Approved for the Portfolio public-read slice.

## Decision

1. Portfolio is an independent four-layer module that owns `portfolio_items` and `portfolio_media`.
2. Every Portfolio item belongs to exactly one canonical Department through `portfolio_items.department_id`.
3. The only permitted cross-module project reference is `Portfolio.Infrastructure → Departments.Domain`.
4. Portfolio Domain, Application, and Api must not reference Departments.
5. Departments must never reference Portfolio.
6. Portfolio must not reference CompanyContent.
7. SharedKernel remains deferred; this edge does not justify introducing SharedKernel.
8. The first public endpoint is `GET /api/v1/portfolio` only.
9. The initial production seed contains zero Portfolio items and zero Portfolio media rows.
10. `portfolio_media` is created physically in this slice but is not exposed by the public DTO; Blob delivery remains deferred.

## Consequences

- Architecture tests must allow only the approved Infrastructure → Departments.Domain edge.
- Portfolio queries may join `Departments.Domain.Department` for publication and slug filtering.
- Persistence remains module-neutral under **D-PERSIST**.
