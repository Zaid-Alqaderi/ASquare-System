#!/bin/bash
# Backend-only proof of the login + MFA chain. No Worker or frontend is involved: this script plays the two workers
# by presenting their bearer secrets straight to the Host.
#
#   scripts/verify-backend-auth.sh [host-base-url]      (default http://localhost:8080)
#
# Needs: a running Host in Development (seeded), curl, python3, and WORKER_SECRET_KEY in the identity-worker and
# mfa-worker .dev.vars (the Host seeds its worker rows from those same files at startup).
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
HOST="${1:-http://localhost:8080}"
ZT="$ROOT/infrastructure/cloudflare/zero-trust-environment"

EMAIL="admin@a-square.org"
PASSWORD="AdminPass1234!"
TOTP_SECRET="JBSWY3DPEHPK3PXP" # IdentityDevelopmentAdminSeeder.TotpSecretBase32

read_var() { grep -E "^$2=" "$1" | head -1 | cut -d= -f2- | tr -d "\"'\r"; }
HI_SECRET="$(read_var "$ZT/human-identity/worker/.dev.vars" WORKER_SECRET_KEY)"
MFA_SECRET="$(read_var "$ZT/mfa/worker/.dev.vars" WORKER_SECRET_KEY)"
[ -n "$HI_SECRET" ] && [ -n "$MFA_SECRET" ] || { echo "WORKER_SECRET_KEY missing in a worker .dev.vars" >&2; exit 2; }

totp() {
  python3 - "$TOTP_SECRET" <<'PY'
import base64, hashlib, hmac, struct, sys, time
key = base64.b32decode(sys.argv[1] + "=" * (-len(sys.argv[1]) % 8))
msg = struct.pack(">Q", int(time.time()) // 30)
h = hmac.new(key, msg, hashlib.sha1).digest()
o = h[-1] & 0x0F
print("%06d" % ((struct.unpack(">I", h[o:o + 4])[0] & 0x7FFFFFFF) % 1000000))
PY
}

post() { # post <bearer|-> <path> <json> [extra curl args]  -> prints "<status> <body>"
  local bearer="$1" path="$2" body="$3"; shift 3
  local args=(-sS -o - -w '\n%{http_code}' -X POST "$HOST$path" -H 'Content-Type: application/json' -H 'Accept: application/json')
  [ "$bearer" != "-" ] && args+=(-H "Authorization: Bearer $bearer")
  curl "${args[@]}" "$@" -d "$body"
}
show() { local out="$1"; echo "  HTTP $(tail -n1 <<<"$out")  $(sed '$d' <<<"$out" | cut -c1-500)"; }
field() { python3 -c 'import json,sys; print(json.load(sys.stdin)[sys.argv[1]])' "$1"; }

echo "1) verify-credentials (identity-worker bearer)"
LOGIN_BODY="$(printf '{"email":"%s","password":"%s"}' "$EMAIL" "$PASSWORD")"
out="$(post "$HI_SECRET" /internal-api/v1/auth/verify-credentials "$LOGIN_BODY")"
show "$out"; PROOF="$(sed '$d' <<<"$out" | field mfaPendingProof)"

echo "2) validate pending proof (mfa-worker bearer)"
show "$(post "$MFA_SECRET" /internal-api/v1/mfa/pending-proofs/validate "{\"mfaPendingProof\":\"$PROOF\"}")"

# Bodies are built in variables first: inside $(...) an inline {"a","b"} is brace-expanded and corrupts the JSON.
complete_body() { printf '{"mfaPendingProof":"%s","code":"%s"}' "$1" "$2"; }

echo "3a) negative: wrong code must fail and must not burn the proof"
BODY_WRONG="$(complete_body "$PROOF" 000000)"
show "$(post "$MFA_SECRET" /internal-api/v1/mfa/challenges/complete "$BODY_WRONG")"

CODE="$(totp)"
echo "3b) complete challenge with TOTP $CODE computed independently from the seeded secret"
BODY_OK="$(complete_body "$PROOF" "$CODE")"
out="$(post "$MFA_SECRET" /internal-api/v1/mfa/challenges/complete "$BODY_OK")"
echo "  HTTP $(tail -n1 <<<"$out")  (tokens redacted)"
BODY="$(sed '$d' <<<"$out")"
ACCESS="$(field accessToken <<<"$BODY")"; REFRESH="$(field refreshToken <<<"$BODY")"
echo "  accessToken=$(cut -c1-24 <<<"$ACCESS")... (RS256 JWT: $(cut -d. -f1 <<<"$ACCESS" | base64 -d 2>/dev/null | tr -d '\n' || true))"

echo "3c) negative: the same proof cannot be replayed"
show "$(post "$MFA_SECRET" /internal-api/v1/mfa/challenges/complete "$BODY_OK")"

echo "3d) negative: mfa-worker bearer on an identity-worker route is forbidden"
show "$(post "$MFA_SECRET" /internal-api/v1/auth/verify-credentials "$LOGIN_BODY")"

echo "4) establish browser session (needs X-Requested-With) and call /me with the cookie it sets"
JAR="$(mktemp)"; trap 'rm -f "$JAR"' EXIT
ESTABLISH_BODY="$(printf '{"accessToken":"%s","refreshToken":"%s"}' "$ACCESS" "$REFRESH")"
out="$(post - /api/v1/session/establish "$ESTABLISH_BODY" -H 'X-Requested-With: fetch' -c "$JAR")"
show "$out"
curl -sS -w '\n  HTTP %{http_code}\n' -b "$JAR" "$HOST/api/v1/me"
