# Slug mapping contract (D-20)

## Problem

The approved redesign uses **frontend route keys** in URLs. The database enforces **canonical department slugs**. These must coexist without changing either namespace implicitly.

## Locked mapping

| Frontend route key | Public URL                    | Backend canonical slug | Seed UUID                              | Display order (locked) |
| ------------------ | ----------------------------- | ---------------------- | -------------------------------------- | ---------------------- |
| `it`               | `/departments/it`             | `it-solutions`         | `11111111-1111-1111-1111-111111111101` | 0 (IT first)           |
| `marketing`        | `/departments/marketing`      | `marketing`            | `11111111-1111-1111-1111-111111111103` | 1                      |
| `event-planning`   | `/departments/event-planning` | `event-coordination`   | `11111111-1111-1111-1111-111111111102` | 2 (Events third)       |

Public list order is always **IT → Marketing → Events**. Baseline Migration B aligns `display_order` accordingly. API responses, frontend parity, and ordering tests use this order.

Service slugs remain backend canonical per-department kebab-case (**D-14**).

## Where mapping lives

### Backend

`public_route_key` on the **department root** (stable, non-editable after baseline):

```text
varchar(100) NOT NULL after Migration B
CHECK (public_route_key IN ('it', 'marketing', 'event-planning'))
UNIQUE
```

- Public DTOs expose both `slug` and `publicRouteKey`
- `GET /api/v1/departments/{slug}` accepts **canonical slug only**
- Changing `public_route_key` requires a separate architecture decision

### Frontend

Shared module with bijection helpers for route keys ↔ canonical slugs; used by department routes, start-project wizard, footer, and service filters.

### Tests

| Test                | Asserts                                                                                |
| ------------------- | -------------------------------------------------------------------------------------- |
| Backend integration | Each seed department has expected `public_route_key` ↔ `slug` and locked display order |
| Frontend unit       | Mapping bijection covers exactly three keys                                            |
| Architecture        | No fourth department without decision                                                  |
| Contract            | Eighteen service slugs match redesign + seed                                           |

## Invalid slug behavior

| Context                              | Behavior                                                                  |
| ------------------------------------ | ------------------------------------------------------------------------- |
| `/start-project/{key}` unknown       | `notFound()` (default Next until branded boundary separately implemented) |
| API unknown canonical slug           | Safe 404 ProblemDetails                                                   |
| Careers unknown opportunity on apply | 404                                                                       |
| `/careers/apply`                     | Permanent redirect to `/careers`                                          |

## Drift prevention

- Do not change database canonical slugs without an approved decision and migration
- Do not change frontend URL segments without owner approval and redirect plan
- Do not reorder departments away from IT → Marketing → Events without an approved decision
