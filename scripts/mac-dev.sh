#!/bin/bash
# Launches the local A-Square Internal System only: .NET backend, system frontend (:3002),
# human-identity / MFA frontends, and the three Cloudflare workers (identity / MFA /
# machine).
#
# Runs every service in the background from this script (no Terminal.app / AppleScript).
# Logs land in $TMPDIR/asquare-dev-system/*.log — tail them if something dies.
#
# The public main website is intentionally NOT started here — run it from
# ASquare-Main-Website/scripts/mac-dev.sh so the two stacks stay isolated.
#
# Always kills this stack's ports first, then starts everything fresh.

set -u

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
FRONTEND="$ROOT/frontend"
MFA_FRONTEND="$ROOT/infrastructure/cloudflare/zero-trust-environment/mfa/frontend"
IDENTITY_FRONTEND="$ROOT/infrastructure/cloudflare/zero-trust-environment/human-identity/frontend"
HI_WORKER="$ROOT/infrastructure/cloudflare/zero-trust-environment/human-identity/worker"
MFA_WORKER="$ROOT/infrastructure/cloudflare/zero-trust-environment/mfa/worker"
MACHINE_WORKER="$ROOT/infrastructure/cloudflare/zero-trust-environment/machine-identity/worker"

PORTS=(8080 8787 8788 8789 3000 3001 3002)
TMP_BASE="${TMPDIR:-/tmp}"
TMP_BASE="${TMP_BASE%/}"
LOG_DIR="$TMP_BASE/asquare-dev-system"
mkdir -p "$LOG_DIR"

kill_port() {
    local port="$1"
    local pids
    pids="$(lsof -nP -iTCP:"$port" -sTCP:LISTEN -t 2>/dev/null || true)"
    if [ -n "$pids" ]; then
        # shellcheck disable=SC2086
        kill $pids 2>/dev/null || true
        sleep 0.3
        pids="$(lsof -nP -iTCP:"$port" -sTCP:LISTEN -t 2>/dev/null || true)"
        if [ -n "$pids" ]; then
            # shellcheck disable=SC2086
            kill -9 $pids 2>/dev/null || true
        fi
        echo "Freed :$port"
    fi
}

ensure_npm_bin() {
    local dir="$1"
    local bin="$2"
    if [ ! -x "$dir/node_modules/.bin/$bin" ]; then
        echo "Installing deps in $dir (missing $bin)..."
        (cd "$dir" && npm install)
    fi
}

copy_if_missing() {
    if [ ! -f "$2" ] && [ -f "$1" ]; then
        cp "$1" "$2"
        echo "Copied $(basename "$1") -> $(basename "$2") in $(dirname "$2")"
    fi
}

# Start a service in the background; survives this script exiting (nohup).
start_bg() {
    local name="$1"
    local workdir="$2"
    shift 2
    local logfile="$LOG_DIR/$name.log"
    : > "$logfile"
    (
        cd "$workdir" || exit 1
        exec nohup "$@" >>"$logfile" 2>&1
    ) &
    disown $! 2>/dev/null || true
    echo "Started $name (pid $!) → $logfile"
}

echo "Stopping anything already on Internal System ports (${PORTS[*]})..."
for port in "${PORTS[@]}"; do
    kill_port "$port"
done
# Also kill leftover Host processes that may not be listening yet
pkill -f 'A.Square.InternalSystem.Host' 2>/dev/null || true
pkill -f 'dotnet run --project src/A.Square.InternalSystem.Host' 2>/dev/null || true
sleep 1

copy_if_missing "$MFA_FRONTEND/.dev.vars.example" "$MFA_FRONTEND/.dev.vars"
copy_if_missing "$IDENTITY_FRONTEND/.env.example" "$IDENTITY_FRONTEND/.env.local"
copy_if_missing "$HI_WORKER/.dev.vars.example" "$HI_WORKER/.dev.vars"
copy_if_missing "$MFA_WORKER/.dev.vars.example" "$MFA_WORKER/.dev.vars"
copy_if_missing "$MACHINE_WORKER/.dev.vars.example" "$MACHINE_WORKER/.dev.vars"

ensure_npm_bin "$HI_WORKER" "wrangler"
ensure_npm_bin "$MFA_WORKER" "wrangler"
ensure_npm_bin "$MACHINE_WORKER" "wrangler"
ensure_npm_bin "$MFA_FRONTEND" "next"
ensure_npm_bin "$IDENTITY_FRONTEND" "next"
ensure_npm_bin "$FRONTEND" "next"

echo "Starting A-Square Internal System (background processes)..."
echo "  Backend        http://localhost:8080"
echo "  Frontend       http://localhost:3002"
echo "  Login          http://localhost:3000"
echo "  MFA frontend   http://localhost:3001"
echo "  Workers        :8787 :8788 :8789"
echo "  Logs           $LOG_DIR"
echo "Main website: run separately via ASquare-Main-Website/scripts/mac-dev.sh"

# Backend — same as the manual start that works:
# drop any shell-exported connection string so LocalDotEnv loads .env cleanly.
(
    cd "$ROOT" || exit 1
    unset ConnectionStrings__InternalDatabase
    export ASPNETCORE_ENVIRONMENT=Development
    : > "$LOG_DIR/backend.log"
    exec nohup dotnet run --project src/A.Square.InternalSystem.Host --urls 'http://localhost:8080' \
        >>"$LOG_DIR/backend.log" 2>&1
) &
disown $! 2>/dev/null || true
echo "Started backend (pid $!) → $LOG_DIR/backend.log"

start_bg "hi-worker" "$HI_WORKER" npm run dev
start_bg "mfa-frontend" "$MFA_FRONTEND" npm run dev
start_bg "mfa-worker" "$MFA_WORKER" npm run dev
start_bg "machine-worker" "$MACHINE_WORKER" npm run dev
start_bg "identity-frontend" "$IDENTITY_FRONTEND" npm run dev
start_bg "frontend" "$FRONTEND" npm run dev

echo
echo "Waiting for services..."
bash "$ROOT/scripts/dev-status.sh"
