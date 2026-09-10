# A Square Human Identity frontend

Next.js App Router frontend for human credential authentication.

## Routes

- `/login`
- `/forgot-password`
- `/reset-password?token=...`
- `/activate?token=...`

## Local development

```bash
npm run dev
```

Auth requests go to the Human Identity Worker (`NEXT_PUBLIC_HUMAN_IDENTITY_API_URL`).

After password success, the login page posts the MFA-pending proof to the **MFA Worker** (`POST /api/handoff`), then navigates with `window.location.assign` to `GET /challenge` on that same Worker origin.

## Environment

```text
NEXT_PUBLIC_HUMAN_IDENTITY_API_URL=http://localhost:8787
NEXT_PUBLIC_MFA_FRONTEND_URL=http://localhost:8788
```

`NEXT_PUBLIC_MFA_FRONTE ND_URL` is the public MFA Worker origin, not the private Next.js MFA frontend on port 3001.
