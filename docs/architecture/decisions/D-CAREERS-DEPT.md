---
title: "D-CAREERS-DEPT — Careers department ownership edge"
status: Approved
id: D-CAREERS-DEPT
---

# D-CAREERS-DEPT: Careers department ownership edge

## Status

Approved for the Careers public-read slice.

## Decision

1. Careers is an independent four-layer module that owns `career_opportunities` and `opportunity_skills` in this slice.
2. Every career opportunity belongs to exactly one canonical Department through `career_opportunities.department_id`.
3. The only permitted cross-module project reference is `Careers.Infrastructure → Departments.Domain`.
4. Careers Domain, Application, and Api must not reference Departments.
5. Departments must never reference Careers.
6. Careers must not reference Portfolio or CompanyContent.
7. SharedKernel remains deferred; this edge does not justify introducing SharedKernel.
8. Public endpoints in this slice are exactly:
   - `GET /api/v1/career-opportunities`
   - `GET /api/v1/career-opportunities/{slug}`
9. The initial production seed contains zero career opportunities and zero opportunity skills.
10. `career_applications`, `resume_files`, applicant PII, résumé Blob intake, malware scanning, consent/retention workflows, notifications/outbox, and any public mutation or application routes remain deferred. There is no spontaneous/general application workflow in this slice.

## Consequences

- Architecture tests must allow only the approved Infrastructure → Departments.Domain edge for Careers.
- Careers queries may join `Departments.Domain.Department` for publication and slug filtering.
- Persistence remains module-neutral under **D-PERSIST**.
