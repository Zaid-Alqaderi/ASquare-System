# Website submissions: end-to-end flow check (start-project -> System frontend)

Chain tested with real browsers against the running stack:
website (Next, :3003) -> Express BFF (:4000) -> System Host (:8080, Turnstile + ClamAV + scan worker) -> Postgres -> System frontend (:3002, /management/services).

## Result
| Step | Result |
|---|---|
| Form `/start-project/marketing/social-media-management` (describe) | 201, reference code returned and shown |
| Same form with a PDF attachment | 201; worker scanned it Clean; System page lists it, shows the attachment, download returns the identical bytes |
| Same form with "Request a meeting" (date + slot) | 201; a linked `meeting_bookings` row was created (service_request_id set) |
| Receipt email | `notification_outbox` row `ServiceRequestReceipt` created and marked Sent |
| System page | new requests appear as `Submitted` (workflowVersion 1), history shows the scan event |

## Bugs found and fixed
1. **Express BFF never sent `X-Requested-With: fetch`.** The Host's CSRF guard (D-037, `CsrfProtectionMiddleware`) rejects every state-changing request without it, so every public POST (service request, career application, meeting booking) was answered 400 "CSRF header is required". Fixed in `ASquare-Main-Website/apps/api/src/lib/system-api-client.ts` (both JSON and multipart paths). api tests 28/28, tsc clean.
2. **Host had no Turnstile secret** -> 503 "Turnstile verification is temporarily unavailable". Added the Cloudflare always-pass TEST secret to the System `.env` (gitignored, local only; pairs with the website's dummy site key `1x00000000000000000000AA`). Production needs a real secret.

## Findings not fixed
- `GET /api/v1/meeting-bookings/availability` (in API_CONTRACT.md) is implemented by neither Express nor the Host (404). The website silently falls back to local slots, so an already-booked slot is still offered.
- The System page does not show the meeting booking that came with a service request (no link in the detail DTO). Meeting bookings have their own review endpoints (`/api/v1/submissions/meeting-bookings`) and no page yet.
- Nobody on staff is notified of a new submission (only the requester's receipt is queued).
- The form has no title field; the request title is the service name.
- Website port: `:3000` is taken by the identity login app, so the website runs on `:3003`. The website's `.env` points CORS/site origin to `:3000`.
- Host must be started with `ASPNETCORE_ENVIRONMENT=Development` in the process environment; `.env` alone does not enable loading `.env`.

## Test data left in the dev DB
4 service requests (requester "Flow Tester ..."), 1 meeting booking, their outbox rows. The website `.env` was temporarily switched to `NEXT_PUBLIC_CMS_PREVIEW=false` for the test and restored to `true`.
