# Six-feature compatibility and verification report

Date: 2026-09-11  
Target: `ghaith` working tree based on `origin/main`; base `HEAD` `d44a5090e0eabc91977ec86b724d238229d529a8`  
Authoritative source: `origin/main` at `d44a5090e0eabc91977ec86b724d238229d529a8`  
Initial frontend reference: `origin/a-square-internal-system` at `22680835129cc5fb215967cd3beb147afe3a9775`

## Direct answer

The six feature slices are now implemented on `ghaith` as staged, contract-bound adapters and UI flows over the shared `main` foundation. They are not being represented as production-complete: the six coordination pages still say `Status: Not started`, public-site reconciliation is still open, and later physical models remain gated by the authoritative documents.

The implementation therefore follows the documented boundary: public-integrated features use typed external adapters and fail closed until their approved contract/provider is configured; Chat persistence is separately gated until its physical model and File-storage contract are ratified. The frontend, local fixture, backend contracts, authorization rules and verification harness are present for review and local testing.

## Latest requested work — Website contract and Chat persistence

- The local public Website repository supplied for reconciliation was verified at `codex/website-management-api@187a91cbb1ec3a5e23c90bad006ffebe407674ff`; its source tree remained clean. The Internal adapter now validates at startup that enabling Website management requires a safe HTTPS/loopback `BaseUrl` and an absolute workload `Scope`. A disabled-management regression test also proves that no mutation request is sent to the remote Website.
- The public Website management API builds successfully and its architecture/functional suites passed (68/68 and 158/158). Its broader integration run is blocked on the host OS: the existing submission temp-spool tests intentionally reject macOS with `The submission temp spool is only supported on Windows and Linux`; this is a public-repository baseline/environment issue, not an Internal adapter defect. The public mutation switch remains `WebsiteIntegration:EnableMutations=false`, and no live Entra workload identity was available, so live Website mutation success is not claimed.
- Chat was checked against the exact documentation gate before activation. The refreshed documents ratify only the 11-table Internal foundation and explicitly prohibit generating a later EF migration from the logical Chat model alone. A candidate Chat configuration-only project/persistence layering was compiled, but the generated Chat migration was deliberately removed before application because no physical Chat/File-storage approval or migration-order approval exists. The original 11-table migration and snapshot were restored exactly. No Chat database tables were added, and Chat remains fail-closed rather than running against an unapproved schema.
- No backend defect was found in either existing contract. The remaining blockers are approvals/configuration, not a hidden implementation error: public-site reconciliation plus the Website provider gate, and physical ratification plus central migration ownership for Chat.

The largest remaining incompatibility is the implementation boundary, not the identifier shape: Chat code now uses local `employee_id` references and the shared Employee foundation, with no provider-keyed staff projection. Its proposed archive behavior is aligned with the canonical model: `archived_at` belongs to the conversation root, not to memberships. However, Chat tables are still not part of the central ratified migration snapshot, and the physical Chat/File-storage model is not approved by the refreshed documents. It must not be described as production-complete until those gates are approved and the single migration stream is updated accordingly.

## Documentation and database checks

- `docs/internal-system/`, `documentation/`, and `features/` were compared against `origin/main`; both worktree and index comparisons are exact.
- All document folders in the repository were searched. The authoritative feature index and all six requested feature pages remain `Not started`.
- D-007 is respected by the ratified foundation: one dedicated Internal PostgreSQL database, one `InternalSystemDbContext`, one central migration assembly/snapshot/stream, and the `internal` schema.
- The separate Website PostgreSQL database remains an external owner accessed through HTTP/API adapters; no public Website tables were added to the internal foundation.
- The physical foundation remains the 11 ratified tables. No public content, career, service, submission, attachment, or outbox tables were recreated.
- A cross-document conflict remains for Chat archive scope: `REQUIREMENTS_BASELINE.md` says a conversation may be archived per employee, while `CANONICAL_DATA_MODEL.md` defines `chat_conversations.archived_at` on the shared conversation root and no member archive column. The implementation follows the canonical data model; an approved decision is still required before this behavior can be called compliant with every source document.
- The imported historical public-backend snapshot `182d202` is incomplete for management integration: it contains public reads and public submission acceptance, but not the actor-bound management routes. A separate local public-website repository was subsequently found at `/Users/alex/Documents/ChatGPT/ASquare-Main-Website`, clean on `codex/website-management-api` at `187a91cbb1ec3a5e23c90bad006ffebe407674ff`. Its D-22 document and implementation provide a concrete candidate contract for `/api/internal-integration/v1` content, career, service and submission management routes, including workload JWT and actor-header requirements. It is not `origin/main` of this internal repository and its production mutation gate remains disabled, so this evidence does not replace the still-required reconciliation approval.

## Six-feature compatibility findings

1. Website content: the target UI and adapter cover site/department reads, drafts, publish/unpublish, history/restore and catalog actions. This is staged adapter work, not approved production integration; archive and the public contract remain gated.
2. Careers: the target UI/adapter covers list/filter, create/edit, open/close/archive and history-style flows. Alignment against the public D-22 candidate contract found locally identified and repaired a real shape gap: career detail/create/update now carries ordered `skills`, matching the public management contract. The client still maps public `Open` to the UI’s existing `Published` label without changing the public contract. Public reconciliation and the live mutation gate remain pending.
3. Career submissions: the target UI/adapter covers inbox/detail, transitions, required reasons, history, conflict handling and CV download. Live public ownership, status definitions, outbox and attachment contract remain unreconciled.
4. Services: the target UI/adapter covers department-scoped list/detail, create/draft, publish/unpublish/archive/restore and catalog actions. Public ownership and physical compatibility remain gated.
5. Service submissions: the target UI/adapter covers inbox/detail, transitions, required closure reasons, history, conflicts and attachment download. It is not live-verified against the external Website API.
6. Chat: the target UI/fixture covers conversations, messages, direct/group creation, staff search, send/edit/delete/read, conversation archive/unarchive, membership, ownership, attachments and realtime fallback. The code uses canonical local `employee_id` participants, explicit membership visibility/read-cursor fields, and conversation-level `archived_at` as required by the canonical data model. Its physical tables/migration remain outside the refreshed main ratification boundary. Group-owner administrator appointment/removal now uses the canonical `Administrator` role and has a dedicated role-management contract; pending-scan attachments are rejected until the external File-storage scanner marks them `Clean`.

## Changes and repair

Work-specific files changed or added include:

- `frontend/src/services/internal-api.ts`
- `frontend/src/features/dashboard/components/ManagementPages.tsx`
- `scripts/fixtures/internal-api.mjs`
- `scripts/playwright/six-features-flow.js`
- `scripts/verify-six-features.sh`
- `src/A.Square.InternalSystem.Host/MainCurrentActorAccessor.cs`
- `src/A.Square.InternalSystem.Host/AssemblyInfo.cs`
- `tests/A.Square.InternalSystem.FunctionalTests/HostFoundationTests.cs`
- the root `src/` host, persistence, authorization and six staged feature adapter/module trees
- the root `tests/` foundation/functional test projects and the Markdown report

The imported `frontend/`, `src/`, `tests/`, solution and supporting configuration files are the target-branch migration from the refreshed `main` layout. No source-branch file was edited.

- Added/retained typed frontend API wiring and the six-feature UI/fixture verification assets under `frontend/` and `scripts/`.
- Added root-layout adapter/controller code under `src/Modules/BusinessFeatures`, `Careers`, `ContentGovernance`, `Departments`, `Submissions`, `WebsiteIntegration`, and `Chat`.
- Reworked Chat persistence and the frontend/fixture contracts from provider tenant/object pairs to local `employee_id` values, including explicit member visibility, local sender/actor attribution, membership rejoin behavior, and the documented single-employee member route.
- Added central-host authentication/identity handoff wiring without anonymous access or a browser bypass.
- Added a fail-closed Website-management readiness switch (`WebsiteApi:ManagementEnabled`, default `false`) so actor-bound public-site writes and downloads cannot run before public reconciliation and the external contract are approved. Public read adapters remain separate.
- Added strict Website-management configuration validation and regression coverage: management cannot start with an unsafe/missing API URL or workload scope, and the disabled path makes zero remote calls.
- Added a fail-closed Chat persistence gate: the default runtime does not compose unratified Chat tables into the EF model; Chat persistence requires explicit `Chat:Persistence:Enabled=true` only after the documented physical-model/migration approval.
- Added Chat module project boundaries and a configuration-only model project as preparation for a future approved migration. The central catalog was intentionally not changed, so the current model remains the documented 11-table foundation.
- Matched the candidate public career-management contract by adding ordered career skills to the backend management DTO/commands, strict frontend response parsing, the management form, fixture data and the Playwright round-trip assertion.
- Hardened the fail-closed Chat gate so the staff directory, participant lookup, attachments and realtime membership/audience also return unavailable implementations when Chat tables are not composed; configured attachment storage can no longer query absent tables accidentally.
- Fixed historical Chat membership rejoin handling so repeated leave/rejoin cycles select the latest retained membership row instead of assuming one historical row. Invalid/null group participants are rejected by domain validation.
- Removed the unbacked `CareerReviewer` scope that had been manufactured from ordinary department role assignments; only roles and committee membership present in the ratified foundation are forwarded to external adapters.
- Preserved dependency error states in Head-scoped Careers/Services resource prechecks: an unavailable Website provider is no longer disguised as a resource 404, while out-of-scope and genuinely missing records remain non-disclosing 404s.
- Corrected the Chat UI and browser verifier to respect the documented boundary: Direct conversation membership is immutable in the UI, only Group owners/administrators see membership controls, only Group owners see transfer controls, and the verifier creates a Group before testing add/remove/ownership operations. Direct creation now rejects multiple selected employees unless a group title is supplied.
- Added Chat conversation archive/unarchive operations and normal/archive filtering while preserving the authoritative global conversation `archived_at` model. An interim per-member archive change was rejected after rechecking `CANONICAL_DATA_MODEL.md` and removed before final verification.
- Fixed one genuine backend startup defect: `AddSignalR()` was missing before `/hubs/chat` was mapped. The fix is in `src/Modules/Chat/A.Square.InternalSystem.Chat.Api/ChatApiServiceCollectionExtensions.cs`; the existing Host functional tests caught and verified it.
- Fixed one genuine backend authorization-context defect: the actor resolver now recognizes the seeded `ADMINISTRATION_COMMITTEE` membership through the ratified stable group ID, so committee members receive the documented submission-read capability and actor propagation. Added a regression test for the normalized seeded code.
- Fixed one genuine Chat attachment boundary defect: staged `PendingScan` files could previously be claimed by message creation. Chat message attachment resolution now requires `Clean`, matching the canonical File-storage rule; rejected/unscanned files remain unavailable.
- Matched the canonical Chat membership vocabulary and owner-only administrator appointment rule with the `Administrator` enum value, API route, typed client, UI control and fixture/browser coverage.
- No backend endpoint-logic defect was found in the ratified 11-table foundation.

## Verification

Commands run:

```bash
cd /tmp && dotnet restore /Users/alex/Documents/ChatGPT/ASquareInternalSystem/A.Square.InternalSystem.slnx --locked-mode
cd /tmp && dotnet build /Users/alex/Documents/ChatGPT/ASquareInternalSystem/A.Square.InternalSystem.slnx --configuration Release --no-restore -p:IsTestingPlatformApplication=false
cd /tmp && dotnet test /Users/alex/Documents/ChatGPT/ASquareInternalSystem/A.Square.InternalSystem.slnx --configuration Release --no-build -p:IsTestingPlatformApplication=false
npm run build --prefix frontend
npm run verify:six-features
```

Results:

- Locked restore: PASS.
- Release build: PASS.
- Architecture tests: PASS, 9/9.
- Functional tests: PASS, 13/13, including the Website contract/configuration tests plus the committee-membership, canonical Chat-role, and clean-attachment regression assertions.
- PostgreSQL foundation tests: PASS, 28/28.
- Frontend production build: PASS.
- Playwright fixture run: PASS, desktop `1440×900` and mobile `390×844` checks for all six feature areas; archive/unarchive, downloads, navigation, search, theme toggle, screenshots, career-skills load/create round trips, and Chat administrator appointment/removal. The mobile assertions were made state-independent after the desktop lifecycle checks so they verify responsive rendering without relying on an already-mutated fixture row.
- Browser console: no unexpected errors; the only console error was the fixture’s expected realtime refusal, which was allowlisted.
- Targeted authenticated tests for the six business domains: BLOCKED/DEFERRED. The refreshed documents mark those feature pages `Not started`, require public reconciliation and physical-model approval before feature migrations, and the target’s default runtime deliberately leaves Website mutations and Chat persistence fail-closed. The passing backend suite therefore verifies the ratified foundation and host/auth boundaries, not production CRUD against unratified six-feature tables.
- Plain `dotnet test ... --no-build` without the repository’s test-platform property: BLOCKED on this host by the .NET 10 Microsoft Testing Platform VSTest deprecation. The verifier’s supported `-p:IsTestingPlatformApplication=false` invocation passed all three test projects.
- Separate Website contract candidate validation (read-only, `/Users/alex/Documents/ChatGPT/ASquare-Main-Website`, branch `codex/website-management-api`, commit `187a91cbb1ec3a5e23c90bad006ffebe407674ff`): locked restore PASS, Release build PASS, architecture tests PASS 68/68, and functional security tests PASS 158/158. Its source tree remained clean.
- Latest artifacts: [Playwright run](/Users/alex/Documents/ChatGPT/ASquareInternalSystem/output/playwright/six-features/20260910T220409Z/summary.md). The final run passed with desktop/mobile screenshots for all six areas, downloads, archive/unarchive, navigation, search, theme toggle, career-skills round trips, Chat administrator appointment/removal, and no unexpected HTTP or page errors. The only browser console error was the explicitly expected realtime WebSocket refusal.
- Latest rerun artifacts: [Playwright run](/Users/alex/Documents/ChatGPT/ASquareInternalSystem/output/playwright/six-features/20260911T001854Z/summary.md). It passed the same desktop/mobile six-feature fixture flow after the Website validation and Chat project-boundary checks.

Live Entra authentication and the external Website API were not available, so authenticated live-browser success and contract compatibility cannot be claimed. The installed runtime is also Node 20/npm 10 while the repository policy requires Node 24/npm 11; the run continued with a warning. The repository keeps `global.json` pinned to the documented SDK `10.0.400`; this host has `10.0.302`, so .NET commands were run from `/tmp` as a local SDK-selection workaround.

## Remaining work / gates

- Complete and approve public Website schema/contract reconciliation before treating features 1–5 as production integrations.
- Reconcile and ratify the D-22 candidate contract from the local public-website branch against internal `origin/main`, then enable `WebsiteApi:ManagementEnabled` only with the real workload identity/provider configuration. The public branch’s `WebsiteIntegration:EnableMutations` also remains false.
- Ratify each later feature’s physical model, constraints/indexes, ownership, contracts and migration order.
- Approve the Chat physical model and File-storage contract, then add its tables to the same central migration stream before enabling `Chat:Persistence:Enabled`.
- After those approvals, generate and review the Chat migration through `A.Square.InternalSystem.Persistence` only, add PostgreSQL regression coverage for the approved constraints, and enable Chat only in an environment where that migration has been applied.
- Supply the real authentication/provider configuration and rerun authenticated browser and external-contract tests.
- Add the required role, cross-department, inactive-employee, committee read-only, idempotency, lifecycle, private-membership, download-access and concurrency tests when the corresponding feature contracts and physical models are ratified.
- Keep unsupported mock-backed areas unchanged.

## Delivery confirmation

- `origin/main` remained at `d44a5090e0eabc91977ec86b724d238229d529a8`.
- `origin/a-square-internal-system` remained at `22680835129cc5fb215967cd3beb147afe3a9775`.
- The source branches and source trees were not modified.
- No push was initiated during this work. The local reflog contains pre-existing `origin/ghaith` remote-tracking updates recorded as `update by push` on 2026-09-02; those entries predate this verification work and were not created by these steps.
