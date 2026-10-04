# Phase 0 — Test Baseline

- Status: **Evidence only.** Nothing was fixed to produce these numbers.
- Measured: 2026-09-25
- Commit: `4eeb5e6174f47ea756c11d9ad9e359b5285a0a25` (`integration/internal-system`, "Add Submissions:Workers:Enabled switch and disable hosted workers in test hosts"; 70 commits ahead of `origin/main` `7e311e8`)
- Working tree at measurement time: clean (Task 3 edits were made **after** the run; see "After Task 3" below).

## Environment

| Item | Value |
|---|---|
| OS | macOS 26.6.2 (Darwin 25.6.0), arm64 |
| .NET SDK / runtime | 10.0.400 (`global.json`) / 10.0.11 |
| Test runner | xunit.v3 4.0.0 on Microsoft.Testing.Platform (`dotnet test --solution A.Square.InternalSystem.slnx`) |
| Docker | Docker Desktop 29.7.2 |
| Postgres (dev compose) | `postgres:17-alpine` → PostgreSQL 17.11, `docker/infrastructure/postgres/docker-compose.yml`, healthy |
| Postgres (tests) | Testcontainers `postgres:17-alpine` (`PostgreSqlFixture`), one disposable database per test |
| ClamAV | `clamav/clamav:stable` (amd64 image under emulation) → ClamAV 1.5.4, `docker/infrastructure/clamav/docker-compose.yml`, healthy |

Commands: `docker compose -f docker/infrastructure/postgres/docker-compose.yml --env-file docker/infrastructure/postgres/.env up -d`, `docker compose -f docker/infrastructure/clamav/docker-compose.yml up -d`, `dotnet build A.Square.InternalSystem.slnx`, `dotnet test --solution A.Square.InternalSystem.slnx --no-build`.

Build: succeeded, 0 errors (one transient MSB3026 file-copy retry warning from concurrent build servers).

## Result

**982 tests: 981 passed, 0 failed, 1 skipped.** Duration 3 m 32 s.

| Test project | Total | Passed | Failed | Skipped |
|---|---:|---:|---:|---:|
| A.Square.InternalSystem.ArchitectureTests | 21 | 21 | 0 | 0 |
| A.Square.InternalSystem.Bootstrap.Cli.UnitTests | 22 | 22 | 0 | 0 |
| A.Square.InternalSystem.Calendar.UnitTests | 108 | 108 | 0 | 0 |
| A.Square.InternalSystem.Employment.UnitTests | 3 | 3 | 0 | 0 |
| A.Square.InternalSystem.EmploymentPortal.UnitTests | 37 | 37 | 0 | 0 |
| A.Square.InternalSystem.FileStorageTests | 14 | 14 | 0 | 0 |
| A.Square.InternalSystem.FilesRepository.UnitTests | 28 | 28 | 0 | 0 |
| A.Square.InternalSystem.FunctionalTests | 276 | 276 | 0 | 0 |
| A.Square.InternalSystem.MeetingDetails.UnitTests | 27 | 27 | 0 | 0 |
| A.Square.InternalSystem.PostgreSqlIntegrationTests | 283 | 282 | 0 | 1 |
| A.Square.InternalSystem.Profiles.UnitTests | 42 | 42 | 0 | 0 |
| A.Square.InternalSystem.TaskManagement.UnitTests | 21 | 21 | 0 | 0 |
| A.Square.InternalSystem.VendorDirectory.UnitTests | 100 | 100 | 0 | 0 |
| **Total** | **982** | **981** | **0** | **1** |

Per-project totals come from `--list-tests` discovery (FileStorageTests from its in-process runner); the solution-level total (982) is the runner's own figure and matches the sum.

## Failing tests by root cause

None. There are no failures to group.

The single skip is `PostgreSqlIntegrationTests.ClamAvScannerTests.Real_clamd_accepts_clean_content_and_rejects_the_eicar_test_file` — opt-in, skipped with "CLAMD_HOST is not set; real ClamAV was not exercised." It was then run separately against the local `clamd` (`CLAMD_HOST=127.0.0.1 dotnet test --project tests/A.Square.InternalSystem.PostgreSqlIntegrationTests --no-build --filter-class "*ClamAvScannerTests"`): 13/13 passed, including real clean-content and EICAR handling. So the real scanner path works against a live `clamd` on TCP 3310.

## Comparison with the last recorded run

| Run | Commit | Total | Failed | Failure rate |
|---|---|---:|---:|---:|
| Last recorded | `daf4bb6` | 916 | 146 | 15.9 % |
| This baseline | `4eeb5e6` | 982 | 0 | 0 % |
| Delta | +2 commits | +66 | −146 | |

The two commits after `daf4bb6` are `95b5b45` ("Fix stale migration-history assertions and AddFilesRepository Down, sync module work") and `4eeb5e6` ("Add Submissions:Workers:Enabled switch and disable hosted workers in test hosts"). Their messages match the kinds of failure a migration-history and hosted-worker problem would produce, which is the likely explanation for the drop. That attribution comes from the commit messages only; the `daf4bb6` run was not re-executed, so its 146 failures were not re-grouped here.

## What this baseline does and does not prove

- It proves the branch builds and its own tests are green on a machine with Docker running.
- Green does not mean the launch-blocking design problems are absent. Several tests assert the *current* shape (for example, migration-history assertions and the `Identity`-plus-`Organization` split). Phase 1 changes those shapes, so expect deliberate test rewrites.
- Tests need Docker (Testcontainers). With no Docker daemon, PostgreSqlIntegrationTests and FunctionalTests cannot run.

## After Task 3

Task 3 added `tests/A.Square.InternalSystem.FunctionalTests/LocalDotEnvTests.cs` (6 cases: 5 non-Development environments proving `.env` is skipped, 1 Development control proving it still loads). The full suite was re-run after all Phase 0 code and doc changes: **988 tests, 987 passed, 0 failed, 1 skipped** (the same opt-in ClamAV test), 3 m 28 s. The +6 is exactly the new tests.
