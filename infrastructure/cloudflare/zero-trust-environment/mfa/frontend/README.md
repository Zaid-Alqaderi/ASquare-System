# A Square MFA frontend

Next.js App Router frontend for Human MFA after password sign-in and after account activation.

## Routes

- `/` — continue to Human Identity sign-in
- `/challenge` — TOTP or recovery-code verification (gated by the MFA Worker cookie)
- `/enrollment?token=...` — authenticator enrollment after activation (opaque token in the URL; proof stays in an HttpOnly cookie)
- `/enroll` — redirects to `/enrollment`

Human Identity posts the MFA-pending proof to the MFA Worker (`http://localhost:8788/api/handoff`), then navigates to `/challenge` on the MFA frontend origin. Enrollment after activation hits this app on port **3001**, then same-origin `/api/*` is rewritten to the Worker.

## Local development

```bash
cp .dev.vars.example .dev.vars
npm run dev
```

The app listens on port **3001**. Local variables come from `.dev.vars` (Wrangler/Vinext convention).

## Environment

See [`.dev.vars.example`](.dev.vars.example).

| Variable | Default | Purpose |
| --- | --- | --- |
| `NEXT_PUBLIC_HUMAN_IDENTITY_FRONTEND_URL` | `http://localhost:3000/login` | Sign-in link target |
| `NEXT_PUBLIC_MAIN_FRONTEND_URL` | `http://localhost:3002` | Redirect after Host session cookies are established |
| `NEXT_PUBLIC_INTERNAL_API_URL` | `http://localhost:8080` | Host origin for `POST /api/v1/session/establish` |
| `NEXT_PUBLIC_MFA_API_URL` | `http://localhost:8788` | MFA Worker origin for `/api` rewrites |
| `NEXT_PUBLIC_MFA_USE_MOCK` | on unless set to `false` | Local mock adapter for challenge preview. Enrollment APIs always call the Worker. Set `false` for real challenge completion. |
| `MFA_FRONTEND_ORIGIN` | `http://localhost:3001` | This app’s origin (asset prefix / CORS in local Next config) |

Do not log the MFA-pending proof or enrollment token.

## Cloudflare deploy

Private Worker `asquare-mfa-frontend` via vinext; public traffic only through the edge gateway. Production env vars: see [`.dev.vars.example`](.dev.vars.example) for local names and [`../../DEPLOYMENT.md`](../../DEPLOYMENT.md) for gateway hostnames.

```bash
npm run deploy
```
