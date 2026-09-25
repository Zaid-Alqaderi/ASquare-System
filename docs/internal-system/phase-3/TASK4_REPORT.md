# Task 4 (retry) — Frontend fixes re-verified against the real running stack

Both frontend fixes hold against the real running stack, driven through a real Chrome. The retry also turned up one more bug that stopped the MFA frontend from starting, and it is fixed.

## Setup
- Postgres, the Host and all three workers ran in the documented order against the real dev database (`a_square_internal_dev`). The Host booted with zero fail lines.
- All three frontends ran (Human Identity `:3000`, MFA `:3001`, main `:3002`). The Human Identity and MFA frontends are separate apps from the main frontend.
- Browser: the Chrome app on the Desktop, headless, through `playwright-core`, in a fresh profile. A real browser, not a mock.
- Everything is stopped again.

## Bug 1: MFA `session/establish` header
The full login ran in the browser with the real UI. The real computed TOTP `429091` was accepted.

- Fixed code: `POST :8080/api/v1/session/establish` returned 204 with `X-Requested-With: fetch` and set `identity_access` and `identity_refresh`. The browser then landed on `:3002` with the dashboard rendered.
- Cookies after login:
  - `identity_access`: Path `/`, HttpOnly, about 15 min.
  - `identity_refresh`: Path `/api/v1/session/refresh`, HttpOnly, about 14 days.
- Before the fix: I ran the same UI flow with the header stripped in flight. The establish call returned 400 and the page showed "Signed in, but the session could not be established".

## Bug 2: refresh and retry
Each case ended with the user still signed in on the app page, with no login redirect.

| Scenario | What the browser did |
|---|---|
| Access cookie gone (what happens at expiry) | `/me` 401 → one `POST session/refresh` 204 (both cookies reissued, refresh token rotated) → `/me` 200 |
| Garbage access cookie | same sequence |
| Two requests failing at once | Dev mode fires `/me` twice; both got 401 and there was exactly one refresh call, so the single-flight logic works |
| Both cookies gone | refresh returned 400, then redirect to `:3000/login` |

In the database, the session chain shows three rotations, each replaced once. Nothing was revoked without a replacement, so no token-reuse protection tripped.

## New finding: MFA frontend `npm run dev` crashed
It exited at once with `--env-file= is not allowed in NODE_OPTIONS`, because Next passes node's flags on to its dev workers. So `mac-dev.sh` and `win-dev.bat` could never have started that frontend.
- Fixed by loading `.dev.vars` inside `next.config.ts` with `process.loadEnvFile`, and changing the script to plain `next dev --port 3001`.
- The env vars did load: the MFA frontend called the real worker (`POST :3001/api/mfa/challenges/complete` → 200).

## Other things to know
- MFA frontend install: `npm ci` fails there on a peer conflict (`react-server-dom-webpack@^19.3.0` against React 19.2.8). I installed with `--legacy-peer-deps` and did not change `package.json`. Someone should decide what to do about it.
- Main frontend types: `tsc` shows 13 errors, all in `Sidebar` and `shared/config`. None are in the files I changed.
- Cleanup: running `next dev` rewrote `frontend/tsconfig.json` and created `AGENTS.md` and `CLAUDE.md`. I reverted and deleted those.
- What changed since the first pass: nothing in the two fixes themselves. Both pass unchanged against the real stack, so Task 2's key and ring fixes didn't affect them.
- Not covered: activation and password-reset UI were not run, and I did not wait out a real 15-minute expiry. Removing the cookie is what the browser does at expiry.
- Uncommitted files changed in this task:
  - `frontend/src/shared/lib/api/api.config.ts`
  - `frontend/src/shared/lib/api/client/api.client.ts`
  - `infrastructure/cloudflare/zero-trust-environment/mfa/frontend/src/features/mfa/hooks/useChallenge.tsx`
  - `infrastructure/cloudflare/zero-trust-environment/mfa/frontend/next.config.ts`
  - `infrastructure/cloudflare/zero-trust-environment/mfa/frontend/package.json`
- The browser script is `run.mjs` in the session scratchpad (not in the repo).

## Resolved since this report
- The MFA frontend React peer conflict is fixed: `react` and `react-dom` are pinned to `19.3.0` in `mfa/frontend/package.json` (matching `react-server-dom-webpack@^19.3.0`), and a plain `npm install` / `npm ci` resolves with no `--legacy-peer-deps`.
- The main-frontend `next dev` side effects (`frontend/tsconfig.json`, `frontend/AGENTS.md`, `frontend/CLAUDE.md`) were reverted and are not part of the project.
