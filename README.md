# A Square Internal System

This repository contains the A Square Internal System.

- The current Next.js frontend is under `frontend/`.
- Repository-wide documentation is under `documentation/`.
- The shared ASP.NET Core foundation is under the root solution, `src/`, and `tests/` structure.
- The root `features/` directory contains coordination documentation only; the thirteen business features, including Profiles, Calendar, and Meeting Details, remain unimplemented.

## Frontend

From the repository root, install dependencies, build, or start the development server with:

```sh
npm ci --prefix frontend
npm run build --prefix frontend
npm run dev --prefix frontend
```
