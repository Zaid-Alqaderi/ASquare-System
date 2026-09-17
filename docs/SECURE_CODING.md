# Secure Coding and Software Engineering Practices

This is preventative implementation guidance, not a claim that the current code contains every flaw listed below. A confirmed vulnerability requires evidence from the imported source and runtime configuration.

## Engineering principles

### Make boundaries executable

- Keep Public and Internal Hosts separate in code, route registration, configuration, tests, and deployment.
- Keep authorization, validation, transactions, and module dependencies enforceable through shared policies, database constraints, and architecture tests.
- Treat every network payload, claim, route/query value, CMS value, chat message, file, database row originating outside the current aggregate, and third-party response as untrusted.
- TypeScript/C# types are developer aids, not runtime validation.

### Keep commands explicit

- Use dedicated request DTOs. Never bind EF entities directly from HTTP requests.
- Allowlist mutable fields; ignore-nothing validation rejects unknown/duplicate fields where ambiguity is dangerous.
- Server derives IDs, actor identity, roles, scope, status, timestamps, audit values, storage keys, and row versions.
- Use one Application use case per meaningful command. Controllers coordinate HTTP only.

### Protect consistency

- Require explicit `expectedVersion` for concurrent business writes.
- Require idempotency keys for retryable creates/transitions/messages.
- Persist aggregate update and history/audit in one transaction.
- Publish realtime/external side effects only after commit; use an outbox when delivery must survive process failure.
- Make retry behavior and duplicate outcomes part of the API contract.

### Bound resource use

- Bound request body, scalar fields, collection counts, file sizes, decompression ratios, query page sizes, message length, concurrent operations, execution time, and outbound response size.
- Pass `CancellationToken` through controllers, Application ports, EF queries, Blob calls, and background workers.
- Avoid loading complete histories/files into memory.
- Use keyset pagination for high-volume append-only chat history.

### Prefer simple, testable code

- Use EF LINQ and parameterized APIs by default.
- Avoid generic repositories, reflection-based dispatch, dynamic SQL, generic CMS dictionaries, and speculative shared kernels.
- Centralize policy names, status/reason allowlists, error codes, normalization, and time through explicit abstractions.
- Keep functions small around transaction and authorization boundaries, but do not split a coherent rule across many layers.
- Add a package only when the standard framework and existing dependencies cannot solve the requirement safely.

## Common security failures and how to avoid them

### SEC-01 — Broken object-level authorization (IDOR/BOLA)

**Typical mistake:** checking `[Authorize]` or a role, then loading `/career-applications/{id}` without checking the record's Department; trusting a Department query parameter to define scope.

**Impact:** an authenticated user can enumerate or access another Department's submissions, files, or conversations.

**Avoidance:**

- Apply coarse capability authorization and resource-based authorization.
- Scope the database query itself to the actor's approved Department IDs where possible.
- Reauthorize detail, mutation, download, and SignalR group join independently.
- Return `404` for hidden cross-scope resources when existence is sensitive.
- Test allowed and disallowed resources for every role and endpoint.

### SEC-02 — Fail-open authentication/claim handling

**Typical mistake:** treating missing Department/group claims as unrestricted access, trusting display names, or enabling a Development test-auth handler in Production.

**Impact:** privilege escalation or complete internal API exposure.

**Avoidance:**

- Production fails closed on missing/unknown/malformed identity and scope data.
- Use immutable tenant/object/group identifiers, not names.
- Validate the exact capability/Department or committee/CEO rule for the resource.
- Guard test auth with environment and service-registration tests proving it cannot load in Production.
- Never invent fallback tenant/group IDs.

### SEC-03 — Role checks without resource scope

**Typical mistake:** `IsInRole("GlobalAdministrator")` becomes universal access to careers, submissions, or conversations.

**Impact:** broad unauthorized PII and message access.

**Avoidance:** treat business roles as feature gates only. Use resource-based authorization for Department careers/services, content roots, files, and conversations. Global Administrator/CEO chat membership does not imply submission access; committee membership is a separate read-only submission attribute.

### SEC-04 — Mass assignment/overposting

**Typical mistake:** binding requests directly to `CareerOpportunity`, `Service`, status-history, or Chat entities.

**Impact:** clients set status, Department, actor, publication pointers, audit fields, sender IDs, or storage keys.

**Avoidance:** dedicated command DTOs with explicit field mapping; runtime validation; server-derived protected fields; tests with unexpected properties and forged values.

### SEC-05 — Stored XSS through CMS, notes, or chat

**Typical mistake:** accepting HTML/markdown and later rendering it with `dangerouslySetInnerHTML`, `innerHTML`, raw markdown HTML, or an unsafe URL.

**Impact:** session theft, privileged actions, data exfiltration, or persistent compromise of internal users.

**Avoidance:**

- Store normalized plain text for current content, notes, and chat contracts.
- Render strings through normal React interpolation.
- Do not introduce `dangerouslySetInnerHTML`, raw HTML markdown plugins, `innerHTML`, `document.write`, `eval`, or `new Function`.
- If rich text becomes a requirement, make a separate decision, sanitize with an audited allowlist library, centralize the sink, and deploy CSP/Trusted Types defense-in-depth.
- Validate CMS/contact/navigation URLs by exact scheme/host rules; block `javascript:` and unsafe `data:` use.

### SEC-06 — CSRF or unsafe CORS

**Typical mistake:** assuming CORS is authorization, using wildcard origins with credentials, or adding cookie-authenticated mutations without antiforgery/origin protection.

**Impact:** a malicious website causes an authenticated employee's browser to perform internal actions.

**Avoidance:**

- Use one explicit internal portal origin; no wildcard credentialed CORS and no reflected arbitrary origin.
- Treat CORS as a browser relaxation, not an access-control mechanism.
- If authentication uses cookies, require framework antiforgery protection for state-changing requests and apply secure cookie attributes in production.
- If bearer tokens are used, keep them out of URLs/logs/localStorage when possible and still validate allowed origins for browser clients.
- Decide the auth mechanism before final CORS/CSRF implementation; fail closed meanwhile.

### SEC-07 — SQL injection and unsafe dynamic queries

**Typical mistake:** interpolating filter/sort/table/column values into raw SQL.

**Impact:** data disclosure, modification, or database compromise.

**Avoidance:**

- Prefer EF LINQ.
- Use parameterized `FromSql`/`ExecuteSql` APIs when raw SQL is necessary.
- Dynamic identifiers cannot be safely parameterized; map an exact allowlist to constant SQL fragments.
- Never pass client values to `FromSqlRaw`/`ExecuteSqlRaw` string interpolation.
- Test invalid sort/filter identifiers.

### SEC-08 — File-upload validation bypass and decompression bombs

**Typical mistake:** trusting extension/MIME/name, buffering files in memory, parsing unlimited ZIP/XML/image/PDF content, or calling quarantine “Clean.”

**Impact:** malware delivery, memory/disk exhaustion, path traversal, parser exploitation, or reviewer compromise.

**Avoidance:** preserve streaming intake; opaque spool/storage names; exact limits; signature/content agreement; bounded OOXML ZIP/XML, image, and PDF envelope inspection; SHA-256; private quarantine; scanner-owned Clean state; cleanup/reconciliation; mediated downloads. Structural validation is never an antivirus claim.

### SEC-09 — Raw Blob/SAS exposure

**Typical mistake:** returning storage keys, account/container names, SAS URLs, or long-lived download links to the browser/email.

**Impact:** access bypass, link forwarding, data leakage, and poor revocation/audit.

**Avoidance:** internal mediated download with fresh authorization/Clean checks, short streaming lifetime, no-store/nosniff/safe disposition, and append-only access audit.

### SEC-10 — Draft or PII leakage through caching

**Typical mistake:** sharing internal responses through browser/CDN caches or allowing public queries to read active drafts.

**Impact:** unpublished content, submissions, files, or chat data leaks to other users.

**Avoidance:** internal/PII/chat/file responses always `Cache-Control: no-store`; public queries select published pointers only; public cache headers stay endpoint-specific; test response headers and draft isolation.

### SEC-11 — Lost updates and replay

**Typical mistake:** last-write-wins content editing, duplicate workflow transitions after retries, or duplicate chat messages.

**Impact:** overwritten content, contradictory status history, duplicate notifications/messages.

**Avoidance:** explicit row/workflow versions; `409` on stale writes; UUID operation/client IDs with unique constraints; atomic update/history; deterministic replay outcome; concurrency tests against real PostgreSQL.

### SEC-12 — SignalR group treated as authorization

**Typical mistake:** authorizing only the initial connection, using guessable group names, or assuming group membership expires automatically when claims change.

**Impact:** removed users continue receiving messages or join unauthorized rooms.

**Avoidance:** authenticate the hub; use a unique immutable user identifier; authorize every group join; use opaque conversation IDs; reauthorize REST commands; explicitly remove connections on revoked membership; close/reconnect on auth expiration where supported; recover through REST. SignalR groups are routing, not a security boundary.

### SEC-13 — Broadcast before persistence

**Typical mistake:** emitting a SignalR event before the database commit.

**Impact:** clients display messages/actions that never existed or miss committed changes after failure.

**Avoidance:** commit first, then emit a typed event; clients reconcile by persisted ID/sequence and recover via REST. Use an outbox if guaranteed cross-instance delivery becomes required.

### SEC-14 — Unbounded list/search and denial of service

**Typical mistake:** unrestricted page sizes, wildcard text search over PII/chat, loading all history, or no send/download concurrency limits.

**Impact:** database/CPU/memory exhaustion and easier data harvesting.

**Avoidance:** exact filters, maximum page sizes, indexed predicates, keyset chat history, request deadlines/cancellation, rate/concurrency limits, no MVP free-text PII/chat search, and load tests for worst allowed input.

### SEC-15 — Sensitive errors and logs

**Typical mistake:** returning exception text/SQL/Blob errors or logging complete requests, claims, tokens, file names, emails, and chat bodies.

**Impact:** secrets/PII disclosure and easier exploitation.

**Avoidance:** stable Problem Details codes plus trace ID; sanitized structured logs; no request-body/token/claims dumps; log IDs/status/category/duration only; production exception handler; telemetry access controls and retention.

### SEC-16 — Audit history that can be changed or forged

**Typical mistake:** mutable audit rows, client-supplied actor/role/time, cascade deletion, or “admin cleanup” endpoints.

**Impact:** repudiation and hidden abuse.

**Avoidance:** server-derived actor context; append-only typed history/audit; PostgreSQL immutability triggers/permissions; RESTRICT deletes; one transaction with state change; no ordinary delete routes; tests for UPDATE/DELETE rejection.

### SEC-17 — Secrets in source or browser bundles

**Typical mistake:** committed connection strings/SAS/client secrets, `NEXT_PUBLIC_*` secrets, environment dumps, or source maps exposing internals unintentionally.

**Impact:** infrastructure/account compromise.

**Avoidance:** managed identity and secret stores; server-only environment variables; `server-only` boundaries in Next.js where appropriate; assume every browser-visible value is public; secret scanning; review source-map deployment; never log configuration wholesale.

### SEC-18 — Unsafe redirects, URLs, and outbound calls

**Typical mistake:** redirecting to `next`/`returnTo` values, rendering arbitrary CMS URLs, or fetching user-provided URLs server-side.

**Impact:** phishing/open redirect, XSS through dangerous schemes, or SSRF into private services.

**Avoidance:** same-origin relative redirect allowlist; exact HTTPS host/scheme rules; no generic server-side URL fetch feature; resolve DNS/redirects carefully if one is later required; never let clients choose Blob/provider endpoints.

### SEC-19 — Insecure deletion and retention drift

**Typical mistake:** hard deleting roots with history, retaining PII forever, or deleting malicious bytes too late because metadata has a legal hold.

**Impact:** audit loss, privacy breach, or malware persistence.

**Avoidance:** archive/soft-delete business roots; preserve required history; implement D-15 cleanup clocks and deletion ledger; malicious-byte absolute deadlines override legal hold; verify backup/recovery expiry.

### SEC-20 — Dependency and configuration drift

**Typical mistake:** floating package versions, deleting lockfiles, adding a library for convenience, disabling readiness/security checks, or relying on Development defaults in Production.

**Impact:** supply-chain exposure, vulnerable transitive packages, and accidental insecure deployment.

**Avoidance:** central versions and locked restore; vulnerability checks; minimal dependencies; production configuration validation; independent feature switches; no secret defaults; fail-closed startup/readiness for mandatory controls.

## Next.js/React integration rules

- Keep `PUBLIC_API_BASE_URL` server-only; never move backend secrets into `NEXT_PUBLIC_*` variables.
- Validate API payloads at runtime before rendering; do not trust TypeScript interfaces alone.
- Pass only necessary DTO fields from Server Components to Client Components.
- Mark server-only data modules accordingly and avoid environment poisoning.
- Render CMS/chat/submission text through normal JSX escaping.
- Do not cache internal user-specific or submission data in shared Next.js caches.
- Authorize every Server Action/Route Handler independently if the internal portal uses them.
- Deploy a reviewed CSP at the frontend/edge; avoid `unsafe-eval` in production and minimize third-party scripts.
- Validate redirect and URL destinations; use `rel="noopener noreferrer"` where an untrusted external link opens a new browsing context.

## Primary reference baseline

- [ASP.NET Core resource-based authorization](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/resource-based?view=aspnetcore-10.0)
- [ASP.NET Core CORS](https://learn.microsoft.com/en-us/aspnet/core/security/cors?view=aspnetcore-10.0)
- [ASP.NET Core antiforgery](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0)
- [ASP.NET Core rate limiting](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0)
- [ASP.NET Core SignalR authentication and authorization](https://learn.microsoft.com/en-us/aspnet/core/signalr/authn-and-authz?view=aspnetcore-10.0)
- [ASP.NET Core SignalR users and groups](https://learn.microsoft.com/en-us/aspnet/core/signalr/groups?view=aspnetcore-10.0)
- [EF Core SQL queries](https://learn.microsoft.com/en-us/ef/core/querying/sql-queries)
- [Next.js data security](https://nextjs.org/docs/app/guides/data-security)
- [Next.js CSP guide](https://nextjs.org/docs/app/guides/content-security-policy)
- [Next.js production checklist](https://nextjs.org/docs/app/guides/production-checklist)

These links support secure implementation. The imported repository's locked architecture records remain authoritative where they are stricter.
