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

## Environment

```text
NEXT_PUBLIC_HUMAN_IDENTITY_API_URL=http://localhost:8788
NEXT_PUBLIC_MFA_FRONTEND_URL=http://localhost:3001
```
