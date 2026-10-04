# A Square Internal System

This repository contains the A Square Internal System.

- The current Next.js frontend is under `frontend/`.
- Repository-wide documentation is under `documentation/`.
- The shared ASP.NET Core foundation is under the root solution, `src/`, and `tests/` structure.
- The root `features/` directory contains coordination documentation only. Shared Audit, Profiles V1, and Calendar backends are **implemented**. Meeting Details backend is **implemented**; [D-010](docs/internal-system/decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** (migration `20260910165614_AddMeetingDetails`).

## Local development (Docker Compose)

Requires Docker Desktop. Starts the .NET Host, three Next.js apps, three Wrangler workers, Postgres, and ClamAV:

```sh
./scripts/run-on-development.sh          # macOS / Linux
scripts\run-on-development.cmd           # Windows
# same as:
docker compose -f docker-compose.dev.yml up --build
```

Stop with Ctrl+C, or `docker compose -f docker-compose.dev.yml down`. Full setup, migrate, and troubleshooting: [docs/internal-system/deployment/LOCAL_DEVELOPMENT.md](docs/internal-system/deployment/LOCAL_DEVELOPMENT.md).

## Frontend

From the repository root, install dependencies, build, or start the development server with:

```sh
npm ci --prefix frontend
npm run build --prefix frontend
npm run dev --prefix frontend
```
