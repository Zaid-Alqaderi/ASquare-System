# A Square MFA frontend

Next.js App Router frontend for Human MFA after password sign-in.

## Routes

- `/` — continue to Human Identity sign-in
- `/challenge` — TOTP or recovery-code verification (gated by the MFA Worker cookie)
- `/enroll?proof=` — authenticator enrollment, then recovery codes

Human Identity posts the MFA-pending proof to the MFA Worker (`http://localhost:8788/api/handoff`), then navigates to `http://localhost:8788/challenge`. The Worker proxies this Next.js app. Do not point Human Identity at this private origin (`http://localhost:3001`).

## Local development

```bash
npm run dev
```

The app listens on port **3001** as the Worker’s private upstream.

## Environment

| Variable | Default | Purpose |
| --- | --- | --- |
| `NEXT_PUBLIC_HUMAN_IDENTITY_FRONTEND_URL` | `http://localhost:3000/login` | Sign-in link target |
| `NEXT_PUBLIC_MFA_API_URL` | `http://localhost:8788` | MFA Worker origin |
| `NEXT_PUBLIC_MFA_USE_MOCK` | on (anything except `false`) | Local mock adapter while OTP completion is unimplemented |

## Mock adapter

OTP completion through the Worker cookie is not implemented yet. With the mock enabled, a non-empty `proof` is still accepted for local preview of the complete-challenge API.

Happy-path codes:

- Authenticator TOTP: `123456`
- Recovery code: `A1B2C3D4E5`

Enrollment preview (unchanged):

- `http://localhost:3001/enroll?proof=preview`

Do not log the MFA-pending proof.
