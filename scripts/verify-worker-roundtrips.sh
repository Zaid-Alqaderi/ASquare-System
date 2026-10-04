#!/bin/bash
# Worker-to-Host round trips, driven through the real workers exactly as the browsers would call them
# (no worker secret is used by this script; the workers hold them).
#
#   scripts/verify-worker-roundtrips.sh
#
# Needs running: Host :8080, Human Identity worker :8787, MFA worker :8788, Machine Identity worker :8789
# (Development, seeded), plus curl and python3. Machine-client credentials are read from the sibling website repo's
# apps/api/.env when present.
set -uo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
HOST="${HOST:-http://localhost:8080}"
HI="${HI:-http://localhost:8787}"
MFA="${MFA:-http://localhost:8788}"
MACHINE="${MACHINE:-http://localhost:8789}"
ORIGIN="http://localhost:3000"            # Human Identity frontend origin (worker CORS allowlist)
EMAIL="admin@a-square.org"; PASSWORD="AdminPass1234!"; TOTP_SECRET="JBSWY3DPEHPK3PXP"
ENVFILE="$ROOT/../ASquare-Main-Website/apps/api/.env"

fail=0
req() { # req <label> <expect-status> <curl args...>; prints status + body, sets $BODY
  local label="$1" expect="$2"; shift 2
  local out; out="$(curl -sS -o - -w '\n%{http_code}' "$@")"
  local code; code="$(tail -n1 <<<"$out")"; BODY="$(sed '$d' <<<"$out")"
  local mark="ok"; [ "$code" = "$expect" ] || { mark="UNEXPECTED (wanted $expect)"; fail=1; }
  printf '  %-58s HTTP %s [%s]\n' "$label" "$code" "$mark"
  [ -n "${SHOW:-}" ] && printf '      %s\n' "$(cut -c1-200 <<<"$BODY")"
  return 0
}
field() { python3 -c 'import json,sys; print(json.load(sys.stdin).get(sys.argv[1],""))' "$1"; }
totp() { python3 - "$TOTP_SECRET" <<'PY'
import base64, hashlib, hmac, struct, sys, time
key = base64.b32decode(sys.argv[1] + "=" * (-len(sys.argv[1]) % 8))
h = hmac.new(key, struct.pack(">Q", int(time.time()) // 30), hashlib.sha1).digest()
o = h[-1] & 15
print("%06d" % ((struct.unpack(">I", h[o:o + 4])[0] & 0x7FFFFFFF) % 1000000))
PY
}
JSON=(-H 'Content-Type: application/json' -H 'Accept: application/json')
MFAJAR="$(mktemp)"; HOSTJAR="$(mktemp)"; trap 'rm -f "$MFAJAR" "$HOSTJAR"' EXIT

echo "== Machine Identity worker -> Host (machine-client authenticate)"
if [ -f "$ENVFILE" ]; then
  CID="$(grep -E '^MACHINE_CLIENT_ID=' "$ENVFILE" | cut -d= -f2- | tr -d "\"'\r")"
  CSEC="$(grep -E '^MACHINE_CLIENT_SECRET=' "$ENVFILE" | cut -d= -f2- | tr -d "\"'\r")"
  req "valid client" 200 -X POST "$MACHINE/machine-clients/authenticate" -H "X-Client-Id: $CID" -H "X-Client-Secret: $CSEC"
  echo "      -> $(python3 -c 'import json,sys; d=json.load(sys.stdin); print({k:d[k] for k in ("clientId","name")})' <<<"$BODY")"
  req "wrong secret" 401 -X POST "$MACHINE/machine-clients/authenticate" -H "X-Client-Id: $CID" -H "X-Client-Secret: wrong"
else
  echo "  (skipped: $ENVFILE not found)"
fi
req "missing headers" 401 -X POST "$MACHINE/machine-clients/authenticate"

echo "== Human login: Human Identity worker -> Host (verify-credentials)"
LOGIN="$(printf '{"email":"%s","password":"%s"}' "$EMAIL" "$PASSWORD")"
req "wrong password" 401 -X POST "$HI/api/auth/login" "${JSON[@]}" -H "Origin: $ORIGIN" -d "$(printf '{"email":"%s","password":"nope-nope-nope"}' "$EMAIL")"
req "correct password -> MFA_REQUIRED" 200 -X POST "$HI/api/auth/login" "${JSON[@]}" -H "Origin: $ORIGIN" -d "$LOGIN"
echo "      result=$(field result <<<"$BODY")"
PROOF="$(field mfaPendingProof <<<"$BODY")"

echo "== MFA handoff: MFA worker -> Host (pending-proof validate) + cookie"
req "handoff with a bad proof" 401 -X POST "$MFA/api/handoff" -H "Origin: $ORIGIN" -H "Authorization: Bearer not-a-real-proof"
req "handoff with the proof" 204 -X POST "$MFA/api/handoff" -H "Origin: $ORIGIN" -H "Authorization: Bearer $PROOF" -c "$MFAJAR" -D -
echo "      mfa_pending cookie stored: $(grep -c mfa_pending "$MFAJAR")"

echo "== OTP completion: MFA worker -> Host (challenges/complete)"
req "wrong code" 401 -X POST "$MFA/api/mfa/challenges/complete" "${JSON[@]}" -b "$MFAJAR" -d '{"code":"000000"}'
echo "      result=$(field result <<<"$BODY")"
CODE="$(totp)"
req "correct TOTP $CODE -> SIGNED_IN" 200 -X POST "$MFA/api/mfa/challenges/complete" "${JSON[@]}" -b "$MFAJAR" -c "$MFAJAR" -d "{\"code\":\"$CODE\"}"
echo "      result=$(field result <<<"$BODY") accessToken=$(field accessToken <<<"$BODY" | cut -c1-16)... refreshToken=$(field refreshToken <<<"$BODY" | cut -c1-6)..."
ACCESS="$(field accessToken <<<"$BODY")"; REFRESH="$(field refreshToken <<<"$BODY")"
req "replay after success (proof cookie cleared)" 401 -X POST "$MFA/api/mfa/challenges/complete" "${JSON[@]}" -b "$MFAJAR" -d "{\"code\":\"$CODE\"}"

echo "== Host session establish (what the MFA frontend does next)"
req "establish WITHOUT X-Requested-With" 400 -X POST "$HOST/api/v1/session/establish" "${JSON[@]}" -d "$(printf '{"accessToken":"%s","refreshToken":"%s"}' "$ACCESS" "$REFRESH")"
req "establish with X-Requested-With: fetch" 204 -X POST "$HOST/api/v1/session/establish" "${JSON[@]}" -H 'X-Requested-With: fetch' -c "$HOSTJAR" -d "$(printf '{"accessToken":"%s","refreshToken":"%s"}' "$ACCESS" "$REFRESH")"
req "GET /api/v1/me with the cookie" 200 -b "$HOSTJAR" "$HOST/api/v1/me"

echo "== continueUrl (Human Identity worker, valid identity_access cookie -> Host /api/v1/me)"
req "GET /api/auth/session unauthenticated" 200 "$HI/api/auth/session"
echo "      result=$(field result <<<"$BODY")"
req "GET /api/auth/session authenticated" 200 -b "$HOSTJAR" "$HI/api/auth/session"
echo "      result=$(field result <<<"$BODY") continueUrl=$(field continueUrl <<<"$BODY")"
req "POST /api/auth/login already authenticated" 200 -X POST "$HI/api/auth/login" "${JSON[@]}" -H "Origin: $ORIGIN" -b "$HOSTJAR" -d "$LOGIN"
echo "      result=$(field result <<<"$BODY") continueUrl=$(field continueUrl <<<"$BODY")"

echo
[ "$fail" = 0 ] && echo "ALL STATUS CHECKS MATCHED" || { echo "SOME CHECKS DID NOT MATCH"; exit 1; }
