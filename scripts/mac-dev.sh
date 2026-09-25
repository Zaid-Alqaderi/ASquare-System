#!/bin/bash

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
MFA_FRONTEND="$ROOT/infrastructure/cloudflare/zero-trust-environment/mfa/frontend"
IDENTITY_FRONTEND="$ROOT/infrastructure/cloudflare/zero-trust-environment/human-identity/frontend"
HI_WORKER="$ROOT/infrastructure/cloudflare/zero-trust-environment/human-identity/worker"
MFA_WORKER="$ROOT/infrastructure/cloudflare/zero-trust-environment/mfa/worker"
MACHINE_WORKER="$ROOT/infrastructure/cloudflare/zero-trust-environment/machine-identity/worker"

if [ ! -f "$MFA_FRONTEND/.dev.vars" ] && [ -f "$MFA_FRONTEND/.dev.vars.example" ]; then
    cp "$MFA_FRONTEND/.dev.vars.example" "$MFA_FRONTEND/.dev.vars"
fi

if [ ! -f "$IDENTITY_FRONTEND/.env.local" ] && [ -f "$IDENTITY_FRONTEND/.env.example" ]; then
    cp "$IDENTITY_FRONTEND/.env.example" "$IDENTITY_FRONTEND/.env.local"
fi

if [ ! -f "$HI_WORKER/.dev.vars" ] && [ -f "$HI_WORKER/.dev.vars.example" ]; then
    cp "$HI_WORKER/.dev.vars.example" "$HI_WORKER/.dev.vars"
fi

if [ ! -f "$MFA_WORKER/.dev.vars" ] && [ -f "$MFA_WORKER/.dev.vars.example" ]; then
    cp "$MFA_WORKER/.dev.vars.example" "$MFA_WORKER/.dev.vars"
fi

if [ ! -f "$MACHINE_WORKER/.dev.vars" ] && [ -f "$MACHINE_WORKER/.dev.vars.example" ]; then
    cp "$MACHINE_WORKER/.dev.vars.example" "$MACHINE_WORKER/.dev.vars"
fi

echo "Starting A-Square development environment..."
echo "Ensure WORKER_SECRET_KEY is set in each worker .dev.vars and MFA_PENDING_PUBLIC_KEY in the MFA worker."
echo "Dev seed login: a2mby@a-square.org / 12345678 (MFA enrollment required before challenge succeeds)."

osascript <<EOF
tell application "Terminal"
    activate

    -- Backend on localhost:8080 (binds 127.0.0.1 and ::1; do not also list 127.0.0.1 or Kestrel self-conflicts).
    do script "cd '$ROOT' && ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/A.Square.InternalSystem.Host --urls 'http://localhost:8080'"

    delay 2

    -- Human Identity Worker
    do script "cd '$HI_WORKER' && npm run dev" in front window

    -- MFA Frontend
    do script "cd '$MFA_FRONTEND' && npm run dev" in front window

    -- MFA Worker
    do script "cd '$MFA_WORKER' && npm run dev" in front window

    -- Machine Identity Worker
    do script "cd '$MACHINE_WORKER' && npm run dev" in front window

    -- Human Identity Frontend
    do script "cd '$IDENTITY_FRONTEND' && npm run dev" in front window

    -- Main Frontend
    do script "cd '$ROOT/frontend' && npm run dev" in front window
end tell
EOF
