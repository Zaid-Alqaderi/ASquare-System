# A Square Human Identity frontend

Next.js App Router frontend for human credential authentication.

## Routes

- `/login`
- `/forgot-password`
- `/reset-password` (cookie-gated form; email links hit the Worker validate URL first)
- `/activate?token=...` (email entry; Next.js posts `/activation/validate`, then navigates to `/activate`)
- `/activate` (cookie-gated password form)

## Local development

```bash
npm run dev
```

Auth requests go to the Human Identity Worker (`NEXT_PUBLIC_HUMAN_IDENTITY_API_URL`).

Password reset emails link to the Worker `GET /reset-password/validate?token=...`, which sets an HttpOnly proof cookie and redirects to `/reset-password` on this app. The form always opens; submit posts `POST /reset-password/complete` to the Worker with credentials. Invalid proofs redirect back to `/forgot-password?reason=invalid`.

`/activate?token=...` is handled by Next.js, which posts same-origin `/activation/validate` so the Worker can set the activation proof cookie. After success the page navigates to cookie-gated `/activate`. Password complete posts to same-origin `/activation/complete`.

After password success, the app redirects to the MFA Next.js origin (`NEXT_PUBLIC_MFA_FRONTEND_URL`) at `/enrollment?token=...`. Login MFA challenges still post the pending proof to the MFA Worker (`NEXT_PUBLIC_MFA_WORKER_URL`), then navigate to `GET /challenge` on that Worker origin.

## Environment

```text
NEXT_PUBLIC_HUMAN_IDENTITY_API_URL=http://localhost:8787
NEXT_PUBLIC_MFA_WORKER_URL=http://localhost:8788
NEXT_PUBLIC_MFA_FRONTEND_URL=http://localhost:3001
```

`NEXT_PUBLIC_MFA_FRONTEND_URL` is the private MFA Next.js origin used for enrollment after activation. `NEXT_PUBLIC_MFA_WORKER_URL` is the public MFA Worker origin used for login challenges. Do not point enrollment at port 8788.
