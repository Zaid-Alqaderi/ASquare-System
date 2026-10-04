#!/bin/bash
# CEO authenticator setup. Prints a terminal QR code (and the manual-entry key) to add to an authenticator app.
#
#   scripts/ceo-totp.sh --generate <ceo-email>   make a NEW secret, show it once; store it as
#                                                Identity__CeoBootstrap__TotpSecret in your secret store
#   scripts/ceo-totp.sh <ceo-email>              re-show the QR for the secret in $Identity__CeoBootstrap__TotpSecret
#
# The secret is printed only to your terminal. Do not paste it into tickets or chat. Uses the `qrcode` package
# already installed in the MFA frontend.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
export QR_MODULE="$ROOT/infrastructure/cloudflare/zero-trust-environment/mfa/frontend/node_modules/qrcode"

if [ "${1:-}" = "--generate" ]; then
  GENERATE=1; shift
else
  GENERATE=0
fi
EMAIL="${1:-}"
[ -n "$EMAIL" ] || { echo "usage: $0 [--generate] <ceo-email>" >&2; exit 2; }
[ -d "$QR_MODULE" ] || { echo "qrcode module missing: run npm install in the MFA frontend." >&2; exit 2; }

if [ "$GENERATE" = 1 ]; then
  SECRET="$(node -e '
    const a = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567", b = require("crypto").randomBytes(20);
    let bits = "", out = "";
    for (const x of b) bits += x.toString(2).padStart(8, "0");
    for (let i = 0; i < bits.length; i += 5) out += a[parseInt(bits.slice(i, i + 5), 2)];
    process.stdout.write(out);')"
else
  SECRET="${Identity__CeoBootstrap__TotpSecret:-}"
  # Development convenience: fall back to the git-ignored repo .env (read, not sourced).
  [ -n "$SECRET" ] || SECRET="$(grep -E '^Identity__CeoBootstrap__TotpSecret=' "$ROOT/.env" 2>/dev/null | head -1 | cut -d= -f2- | tr -d "\"'\r" || true)"
  [ -n "$SECRET" ] || { echo "Set Identity__CeoBootstrap__TotpSecret (or put it in .env), or use --generate." >&2; exit 2; }
fi

ENC_EMAIL="$(node -e 'process.stdout.write(encodeURIComponent(process.argv[1]))' "$EMAIL")"
URL="otpauth://totp/A%20Square:${ENC_EMAIL}?secret=${SECRET}&issuer=A%20Square&algorithm=SHA1&digits=6&period=30"

echo "Manual-entry key: $SECRET"
[ "$GENERATE" = 1 ] && echo "Store as: Identity__CeoBootstrap__TotpSecret=$SECRET"
echo
node -e 'require(process.env.QR_MODULE).toString(process.argv[1], { type: "terminal", small: true }, (e, s) => console.log(e ? e.message : s))' "$URL"
