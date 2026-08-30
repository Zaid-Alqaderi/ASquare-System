# Content ownership matrix (D-20)

| Code    | Meaning                       |
| ------- | ----------------------------- |
| **PG**  | PostgreSQL published revision |
| **FE**  | Frontend presentation         |
| **DEF** | Deferred — not production     |
| **OPS** | Operational/config            |
| **LEG** | Legal/version-controlled      |

## Highlights

| Item                                                | Class  | Notes                                            |
| --------------------------------------------------- | ------ | ------------------------------------------------ |
| Company/Home/values/CTA                             | PG     | Append-only revisions; aggregate-scoped pointers |
| Mission public copy                                 | PG     | Mission Home block                               |
| Department fields + features + leadership paragraph | PG     | `public_route_key` stable on root                |
| Leadership chrome                                   | FE     |                                                  |
| Stats / identities / portraits                      | DEF    |                                                  |
| Services                                            | PG     | Ordered via service catalog; `slug` varchar(100) |
| Contacts email + Instagram                          | PG     | Ordered solely via contact catalog               |
| LinkedIn / location                                 | DEF    |                                                  |
| Eleven career placeholders                          | DEF    | Remove at FE integration                         |
| Careers CMS                                         | DEF    | Outside initial WP14                             |
| Privacy/terms bodies                                | LEG+FE | Static initially                                 |
| Google verification                                 | OPS    |                                                  |

No unrestricted CMS. Append-only Save never mutates existing revisions. Migration A leaves new root tables empty. Migration B: legacy preflight → insert exactly seven new stable roots (manifest UUIDs) → revisions → typed `SystemBaseline` events → paired published revision/event pointers only. New-root creation is not legacy-row reconstruction.
