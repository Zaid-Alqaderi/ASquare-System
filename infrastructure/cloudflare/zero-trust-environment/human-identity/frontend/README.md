# A Square Human Identity frontend

Next.js App Router frontend for human credential authentication.

## Routes

- `/login`
- `/forgot-password`
- `/reset-password` (cookie-gated form; email links hit the Worker validate URL first)
- `/activate?token=...` (email entry; Next.js posts `/api/activation/validate`, then navigates to `/activate`)
- `/activate` (cookie-gated password form)

## Local development

```bash
npm run dev
```

Auth requests go to the Human Identity Worker (`NEXT_PUBLIC_HUMAN_IDENTITY_API_URL`) under `/api/...`. Local Next.js rewrites `/api/:path*` to `http://localhost:8787/api/:path*`.

Password reset emails link to the Worker `GET /api/reset-password/validate?token=...`, which sets an HttpOnly proof cookie and redirects to `/reset-password` on this app. The form always opens; submit posts `POST /api/reset-password/complete` to the Worker with credentials. Invalid proofs redirect back to `/forgot-password?reason=invalid`.

`/activate?token=...` is handled by Next.js, which posts same-origin `/api/activation/validate` so the Worker can set the activation proof cookie. After success the page navigates to cookie-gated `/activate`. Password complete posts to same-origin `/api/activation/complete`.

After password success, the app redirects to the MFA Next.js origin (`NEXT_PUBLIC_MFA_FRONTEND_URL`) at `/enrollment?token=...`. Login MFA challenges still post the pending proof to the MFA Worker (`NEXT_PUBLIC_MFA_WORKER_URL`), then navigate to `GET /challenge` on that Worker origin.

## Environment

See [`.env.example`](.env.example). Local values use localhost; production builds for Cloudflare Workers should use gateway hostnames (`https://human-identity.a-square.org`, `https://mfa.a-square.org`) — see [`../../DEPLOYMENT.md`](../../DEPLOYMENT.md).

## Cloudflare deploy

This app deploys as private Worker `asquare-human-identity-frontend` (vinext). It is not publicly routed; traffic arrives via the edge gateway Service Binding.

```bash
npm run deploy
```

Local UI development remains `npm run dev` (Next.js on port 3000).

`NEXT_PUBLIC_MFA_FRONTEND_URL` is the MFA UI origin used for enrollment after activation. `NEXT_PUBLIC_MFA_WORKER_URL` is the MFA API entry used for login challenges (`/api/handoff`, `/challenge`).
