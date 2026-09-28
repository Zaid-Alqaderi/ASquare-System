#!/bin/bash
# Launches the whole local A-Square stack: the internal system (backend, frontend, the three
# Cloudflare identity/MFA/machine workers and their two frontends) and the separate main public
# website (web app + BFF), each in its own Terminal tab, then a final tab that waits and prints a
# one-screen status table (also runnable on its own: ./scripts/dev-status.sh).
#
# Safe to re-run: every tab checks its own port first and skips instead of double-launching or
# crashing with "address already in use" if that service is already up. The one exception is the
# .NET backend, which is always killed and restarted fresh — a stale build silently keeps serving
# an old schema/old code with no error (see scripts/check-fresh-backend.sh), which is worse than a
# few seconds of restart.

set -u

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
MAIN_WEBSITE="$(cd "$ROOT/.." && pwd)/ASquare-Main-Website"
MFA_FRONTEND="$ROOT/infrastructure/cloudflare/zero-trust-environment/mfa/frontend"
IDENTITY_FRONTEND="$ROOT/infrastructure/cloudflare/zero-trust-environment/human-identity/frontend"
HI_WORKER="$ROOT/infrastructure/cloudflare/zero-trust-environment/human-identity/worker"
MFA_WORKER="$ROOT/infrastructure/cloudflare/zero-trust-environment/mfa/worker"
MACHINE_WORKER="$ROOT/infrastructure/cloudflare/zero-trust-environment/machine-identity/worker"

if [ ! -d "$MAIN_WEBSITE" ]; then
    echo "Warning: expected the main website checkout at '$MAIN_WEBSITE' (sibling of ASquare-System) but it is not there."
    echo "Its two tabs will fail to cd; everything else still starts."
fi

# --- Config bootstrap: copy each service's example env/vars file the first time only, never overwrite
# a real one. Safe to run on a repo that already has all of these filled in (every branch below is a
# no-op then). WORKER_SECRET_KEY inside each freshly-copied .dev.vars must still be set by hand; the
# workers will fail to authenticate to each other and to the .NET backend until it matches everywhere.
copy_if_missing() {
    if [ ! -f "$2" ] && [ -f "$1" ]; then
        cp "$1" "$2"
        echo "Copied $(basename "$1") -> $(basename "$2") in $(dirname "$2")"
    fi
}

copy_if_missing "$MFA_FRONTEND/.dev.vars.example" "$MFA_FRONTEND/.dev.vars"
copy_if_missing "$IDENTITY_FRONTEND/.env.example" "$IDENTITY_FRONTEND/.env.local"
copy_if_missing "$HI_WORKER/.dev.vars.example" "$HI_WORKER/.dev.vars"
copy_if_missing "$MFA_WORKER/.dev.vars.example" "$MFA_WORKER/.dev.vars"
copy_if_missing "$MACHINE_WORKER/.dev.vars.example" "$MACHINE_WORKER/.dev.vars"
copy_if_missing "$MAIN_WEBSITE/apps/web/.env.example" "$MAIN_WEBSITE/apps/web/.env"
copy_if_missing "$MAIN_WEBSITE/apps/api/.env.example" "$MAIN_WEBSITE/apps/api/.env"

echo "Starting A-Square development environment..."
echo "Ensure WORKER_SECRET_KEY is set (and matches) in each worker's .dev.vars."
echo "Dev seed login: a2mby@a-square.org / 12345678 (MFA enrollment required before challenge succeeds)."

osascript <<EOF
tell application "Terminal"
    activate

    -- Internal backend: 8080. Always killed and restarted fresh (see the header comment above).
    do script "cd '$ROOT' && lsof -ti:8080 -sTCP:LISTEN | xargs -r kill; sleep 1; ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/A.Square.InternalSystem.Host --urls 'http://localhost:8080'"

    delay 2

    -- Human Identity Worker: 8787
    do script "cd '$HI_WORKER' && (lsof -nP -iTCP:8787 -sTCP:LISTEN >/dev/null 2>&1 && echo 'Already running on :8787, leaving it alone.' || npm run dev)" in front window

    -- MFA Frontend: 3001
    do script "cd '$MFA_FRONTEND' && (lsof -nP -iTCP:3001 -sTCP:LISTEN >/dev/null 2>&1 && echo 'Already running on :3001, leaving it alone.' || npm run dev)" in front window

    -- MFA Worker: 8788
    do script "cd '$MFA_WORKER' && (lsof -nP -iTCP:8788 -sTCP:LISTEN >/dev/null 2>&1 && echo 'Already running on :8788, leaving it alone.' || npm run dev)" in front window

    -- Machine Identity Worker: 8789
    do script "cd '$MACHINE_WORKER' && (lsof -nP -iTCP:8789 -sTCP:LISTEN >/dev/null 2>&1 && echo 'Already running on :8789, leaving it alone.' || npm run dev)" in front window

    -- Human Identity Frontend: 3000 (the internal system's login page; NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL points here)
    do script "cd '$IDENTITY_FRONTEND' && (lsof -nP -iTCP:3000 -sTCP:LISTEN >/dev/null 2>&1 && echo 'Already running on :3000, leaving it alone.' || npm run dev)" in front window

    -- Internal system's own frontend: 3002
    do script "cd '$ROOT/frontend' && (lsof -nP -iTCP:3002 -sTCP:LISTEN >/dev/null 2>&1 && echo 'Already running on :3002, leaving it alone.' || npm run dev)" in front window

    -- Main public website, web app: its own default dev port is 3000, which the identity frontend above
    -- already owns in this stack, so this pins 3003 explicitly to avoid that collision.
    do script "cd '$MAIN_WEBSITE/apps/web' && (lsof -nP -iTCP:3003 -sTCP:LISTEN >/dev/null 2>&1 && echo 'Already running on :3003, leaving it alone.' || npm run dev -- -p 3003)" in front window

    -- Main public website, BFF: 4000
    do script "cd '$MAIN_WEBSITE/apps/api' && (lsof -nP -iTCP:4000 -sTCP:LISTEN >/dev/null 2>&1 && echo 'Already running on :4000, leaving it alone.' || npm run dev)" in front window

    -- Waits for the above to finish starting, then prints one status table for the whole stack.
    do script "cd '$ROOT' && bash scripts/dev-status.sh" in front window
end tell
EOF
