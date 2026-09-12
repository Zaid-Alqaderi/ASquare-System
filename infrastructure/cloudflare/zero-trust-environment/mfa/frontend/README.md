# A Square MFA frontend

Next.js App Router frontend for Human MFA after password sign-in and after account activation.

## Routes

- `/` — continue to Human Identity sign-in
- `/challenge` — TOTP or recovery-code verification (gated by the MFA Worker cookie)
- `/enrollment?token=...` — authenticator enrollment after activation (opaque token in the URL; proof stays in an HttpOnly cookie)
- `/enroll` — redirects to `/enrollment`

Human Identity posts the MFA-pending proof to the MFA Worker (`http://localhost:8788/api/handoff`), then navigates to `http://localhost:8788/challenge`. The Worker proxies this Next.js app for challenge. Enrollment after activation hits this app on port **3001**, then same-origin `/enrollment/*` is rewritten to the Worker.

## Local development

```bash
npm run dev
```

The app listens on port **3001**.

## Environment

| Variable | Default | Purpose |
| --- | --- | --- |
| `NEXT_PUBLIC_HUMAN_IDENTITY_FRONTEND_URL` | `http://localhost:3000/login` | Sign-in link target |
| `NEXT_PUBLIC_MAIN_FRONTEND_URL` | `http://localhost:3002` | Redirect after a successful MFA challenge |
| `NEXT_PUBLIC_INTERNAL_API_URL` | `http://localhost:8080` | ASP.NET Host origin used to set session cookies |
| `NEXT_PUBLIC_MFA_API_URL` | `http://localhost:8788` | MFA Worker origin for `/enrollment` rewrites |
| `NEXT_PUBLIC_MFA_USE_MOCK` | on unless set to `false` | Local mock adapter for challenge preview. Enrollment APIs always call the Worker. Set `false` for real challenge completion. |

Do not log the MFA-pending proof or enrollment token.
