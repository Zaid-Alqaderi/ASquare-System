#!/bin/bash

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
MFA_FRONTEND="$ROOT/infrastructure/cloudflare/zero-trust-environment/mfa/frontend"
IDENTITY_FRONTEND="$ROOT/infrastructure/cloudflare/zero-trust-environment/human-identity/frontend"

if [ ! -f "$MFA_FRONTEND/.env.local" ] && [ -f "$MFA_FRONTEND/.env.example" ]; then
    cp "$MFA_FRONTEND/.env.example" "$MFA_FRONTEND/.env.local"
fi

if [ ! -f "$IDENTITY_FRONTEND/.env.local" ] && [ -f "$IDENTITY_FRONTEND/.env.example" ]; then
    cp "$IDENTITY_FRONTEND/.env.example" "$IDENTITY_FRONTEND/.env.local"
fi

osascript <<EOF
tell application "Terminal"
    activate

    -- Backend on localhost:8080 (binds 127.0.0.1 and ::1; do not also list 127.0.0.1 or Kestrel self-conflicts).
    do script "cd '$ROOT' && dotnet run --project src/A.Square.InternalSystem.Host --urls 'http://localhost:8080'"

    delay 2

    -- Human Identity Worker
    do script "cd '$ROOT/infrastructure/cloudflare/zero-trust-environment/human-identity/worker' && npm run dev" in front window

    -- MFA Frontend
    do script "cd '$ROOT/infrastructure/cloudflare/zero-trust-environment/mfa/frontend' && npm run dev" in front window

    -- MFA Worker
    do script "cd '$ROOT/infrastructure/cloudflare/zero-trust-environment/mfa/worker' && npm run dev" in front window

    -- Human Identity Frontend
    do script "cd '$ROOT/infrastructure/cloudflare/zero-trust-environment/human-identity/frontend' && npm run dev" in front window

    -- Main Frontend
    do script "cd '$ROOT/frontend' && npm run dev" in front window
end tell
EOF
