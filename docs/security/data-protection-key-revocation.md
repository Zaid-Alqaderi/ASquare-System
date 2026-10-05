# Data Protection Key Revocation — `913f4121-48cf-44ea-8d44-fd424d00ce74`

- Status: **Revoked (compromised). Do not use, restore or import this key anywhere.**
- Recorded: 2026-09-25 (Phase 0, Task 3)
- Related: [D-038](../internal-system/decisions/D-038-PRODUCTION-DEPLOYMENT-BOOTSTRAP-AND-MIGRATIONS.md) (production key storage), [D-028](../internal-system/decisions/D-028-IDENTITY-VS-ORGANIZATION.md) (Identity owns MFA enrollment)

## What happened

An ASP.NET Core Data Protection key ring file was committed to git:

| Fact | Value |
|---|---|
| Path | `src/A.Square.InternalSystem.Host/keys/data-protection/key-913f4121-48cf-44ea-8d44-fd424d00ce74.xml` |
| Added in | `daf4bb6` (2026-09-24, "refactor: restructure modules and sync integration branch WIP"; merge-conflict "both added") |
| Removed in | `95b5b45` (2026-09-24, "Fix stale migration-history assertions …") |
| Key created / expires | 2026-09-23T22:15:45Z / 2026-12-22T22:15:45Z |
| Algorithms | `AES_256_CBC` + `HMACSHA256` |
| Protection at rest | **None.** The file states "the key below is in an unencrypted form"; the master key is stored in clear text |
| Where it is reachable | Git history of `integration/internal-system` on `origin` (any clone or fork of that branch) |

Deleting the file in `95b5b45` does not remove it from history, and **history is not rewritten** (project rule; other people hold clones). The key is therefore treated as public.

## What the key protected

The only consumer of Data Protection in the code base is `DataProtectionMfaSecretProtector` (`Identity.Infrastructure/Mfa/MfaAdapters.cs`), which encrypts **TOTP secrets** stored in the `protected_secret` column of `identity_mfa_methods` and `identity_mfa_enrollments`. Anyone holding this key and a copy of those columns can read the secrets.

Blast radius today: development databases only. No non-local database has any migration applied and no production Host has run, so no real employee's MFA secret was ever encrypted with this key. If a developer's local database holds MFA methods created while this key was active, treat those secrets as exposed and re-enroll.

## Accepted consequence

MFA enrollments encrypted with the old key become unreadable once the key is removed from a ring. **Development users re-enroll** (delete the affected `identity_mfa_methods` / `identity_mfa_enrollments` rows or reset the dev database, then repeat MFA setup). This was accepted by the repository owner in Phase 0.

## Actions taken and required

| Where | State |
|---|---|
| Tracked files | The key file is not in the working tree. `.gitignore` already excludes `**/keys/`. No other key, `.pem`, `.pfx` or `.env` was ever added in history (checked all added paths). |
| This developer machine | The local ring at `src/A.Square.InternalSystem.Host/keys/data-protection/` holds a **different** key, `af598f85-4e18-44d5-b89a-8dff130ea7d3` (created 2026-09-24T12:55:31Z, never committed). Verified against the compromised id: it is a fresh ring, so no rotation was needed here. |
| Every other developer | If your ring contains `key-913f4121-…xml`: stop the Host, delete that file, start the Host (Data Protection creates a fresh key), re-enroll MFA on your dev accounts. |
| Production | No production ring exists yet. Per D8 the ring is stored in Postgres (`PersistKeysToDbContext`) and protected with a certificate from a Render secret file. **The revoked key must never be imported.** Losing the production keys means all MFA enrollments are lost; this is documented, not mitigated. |

## Follow-ups (Phase 1, not done in Phase 0)

- ~~Replace `PersistKeysToFileSystem` with `PersistKeysToDbContext` + certificate protection (D8).~~ **Done 2026-10-05:** `Program.cs` now registers a `PostConfigureOptions<KeyManagementOptions>` that uses `EntityFrameworkCoreXmlRepository<InternalSystemDbContext>` and `CertificateXmlEncryptor` outside Development, overriding Identity.Infrastructure's `FileSystemXmlRepository` (which still applies in Development only). Still required before production go-live: create the certificate and set `DataProtection__CertificatePath` as a Render secret (`docs/internal-system/deployment/RENDER_SETUP.md`).
- Optional guard: at Development start-up, revoke key id `913f4121-…` through `IKeyManager.RevokeKey` so a stale ring cannot silently keep using it.
- Keep `**/keys/` in `.gitignore`; consider an architecture test that fails if any tracked file matches `**/keys/**`.
