# A Square Internal System — Frontend

Next.js application for the A Square Internal System UI.

## Commands

From this directory:

```sh
npm ci
npm run build
npm run dev
```

Or from the repository root:

```sh
npm ci --prefix frontend
npm run build --prefix frontend
npm run dev --prefix frontend
```

## Auth / API

Set `NEXT_PUBLIC_INTERNAL_API_URL` to the ASP.NET Host origin (default `http://localhost:8080`) so the Employment Portal can create pending accounts, send activation mail, and load the signed-in Identity employee.

Run the app on port **3002** (`npm run dev`) so it does not collide with Human Identity on 3000. Unauthenticated visitors are sent to Human Identity login (`NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL`, default `http://localhost:3000/login`).

After MFA challenge succeeds, the MFA frontend posts tokens to Host `POST /api/v1/session/establish` (cookies on the Host origin). This frontend then sends those cookies with Host requests (`credentials: "include"`). Access Portal is not in the path yet.

Dev seed login (after MFA enrollment): `a2mby@a-square.org` / `12345678`. Start the full local stack with `docker compose -f docker-compose.dev.yml up --build` from the repo root.
