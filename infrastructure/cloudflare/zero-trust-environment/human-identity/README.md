# Human Identity

Human credential authentication.

This worker:

- accepts employee email/password on `/api/auth/login`
- calls the internal ASP.NET `verify-credentials` API as a machine worker
- maps account-state and credential errors to the login frontend
- forwards a backend-issued MFA-pending JWT as `{ result: "MFA_REQUIRED", mfaPendingProof }`

It does **not** sign or verify that JWT. ASP.NET is the sole issuer. The MFA worker is the first verifier. The backend verifies the proof again before creating a session.

It must NOT issue the final Human JWT.

See `docs/security/mfa-pending-proof.md`.
