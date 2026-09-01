# Website Backend Integration Boundary

## Ownership

The Main Website and Internal System are independent products with independent
backends, databases, and migration streams. The Internal Backend never references
Website projects, EF entities, migrations, connection strings, or storage keys.

The Website Backend owns company content, departments, services, portfolio,
careers, and public submission acceptance. The Internal Backend owns employee
authentication/authorization, staff-directory projection, Chat, and the internal
portal.

```text
Website frontend -> Website Backend -> Website database/blob
Internal portal  -> Internal Backend -> Internal PostgreSQL
                                      -> HTTPS Website public API
```

## Existing Website API contract

The Website repository's committed public API is the only integration surface
available to this repository:

| Method | Route | Internal use |
| --- | --- | --- |
| GET | `/api/v1/site` | Published company profile |
| GET | `/api/v1/departments` | Published department list |
| GET | `/api/v1/departments/{slug}` | Published department detail/services |
| GET | `/api/v1/services?department={slug}` | Published service catalog |
| GET | `/api/v1/portfolio` | Published portfolio page |
| GET | `/api/v1/career-opportunities` | Published/open opportunities |
| GET | `/api/v1/career-opportunities/{slug}` | Published opportunity detail |
| GET | `/api/v1/submission-settings` | Public submission limits/readiness |
| POST | `/api/v1/service-requests` | Website-owned public acceptance |
| POST | `/api/v1/career-opportunities/{slug}/applications` | Website-owned public acceptance |

`A.Square.InternalApi.WebsiteIntegration` contains typed HTTPS clients for the
GET routes. Public reads are anonymous by contract; the client still enforces a
configured HTTPS (or loopback HTTP for local development) base URL, bounded
timeouts, cancellation, response-size-safe error mapping, and no-store internal
facade responses.

The Website working branch now also publishes a protected management contract
under `/api/internal-integration/v1/...` for content, careers, services, and
catalog lifecycle operations. Those calls require an Entra workload JWT with
the configured issuer, audience, approved workload ID, and `scp` scope, plus
validated actor-context headers. Mutation calls remain disabled until the
Website deployment owner supplies real identity values and enables the gate.
The Internal client/proxy wiring for these routes is implemented through the
shared authenticated Website transport; no Website database or EF model is
copied here.

The Internal portal exposes those reads through
`/api/internal/v1/website/*`, where normal Internal authorization still applies.
Website-owned submission inboxes and workflow transitions are exposed through
the protected `/api/internal-integration/v1/submissions` contract and proxied by
the Internal portal. Blob/Defender scanning, clean-container configuration,
email delivery, and launch switches remain external launch prerequisites rather
than local copies.

## Persistence boundary

Website state remains code-first in the Website repository's
`PublicWebsiteDbContext`. Internal state is code-first in
`InternalSystemDbContext`; the Internal migration stream currently contains Chat
and `AddStaffDirectory`. Neither host runs `Database.Migrate()` during normal
production startup. Apply reviewed migrations or bundles separately per host.

## Identity and failure behavior

Employee authentication and claims are validated by the configured Internal
authentication adapter. Staff synchronization consumes the
`IStaffDirectorySource` port and upserts only normalized active directory rows;
the source is fail-closed until the authentication/identity owner supplies its
contract. Deactivated rows remain for audit/history but cannot be Chat
participants.

Website API failures map to stable Internal `404`, `400`, `409`, `503`, or
`502` responses without forwarding remote bodies. No write is queued or reported
successful without an approved idempotent Website contract.

## External prerequisites

Production still requires real Entra configuration, the approved staff source,
and (when Internal runs on more than one instance) a Redis SignalR backplane.
Identifiers, credentials, DNS, storage, and provider endpoints are deployment
configuration and must never be committed to this repository.
