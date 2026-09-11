#!/bin/bash

ROOT="$(cd "$(dirname "$0")/.." && pwd)"

osascript <<EOF
tell application "Terminal"
    activate

    -- Backend
    do script "cd '$ROOT' && dotnet run --project src/A.Square.InternalSystem.Host --urls http://127.0.0.1:8080"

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
    do script "cd '$ROOT/frontend' && npm run dev -- --port 3002" in front window
end tell
EOF