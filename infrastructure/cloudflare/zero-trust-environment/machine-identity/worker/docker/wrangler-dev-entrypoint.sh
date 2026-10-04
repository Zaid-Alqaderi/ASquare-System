#!/bin/sh
# Run `wrangler dev` without mutating the host-mounted `.dev.vars`.
# Builds a symlink worktree under /tmp and forces BACKEND_BASE_URL to the Compose service.
set -eu

APP_DIR="${APP_DIR:-/app}"
WORKDIR="${WRANGLER_WORKDIR:-/tmp/wrangler-dev}"
BACKEND_BASE_URL="${BACKEND_BASE_URL:-http://backend:8080}"
WRANGLER_PORT="${WRANGLER_PORT:?WRANGLER_PORT is required}"
WRANGLER_INSPECTOR_PORT="${WRANGLER_INSPECTOR_PORT:?WRANGLER_INSPECTOR_PORT is required}"

rm -rf "$WORKDIR"
mkdir -p "$WORKDIR"

# Symlink project contents so source edits on the bind-mount still hot-reload.
# Skip .dev.vars (patched below) and recreate node_modules link explicitly.
for entry in "$APP_DIR"/* "$APP_DIR"/.[!.]* "$APP_DIR"/..?*; do
  [ -e "$entry" ] || continue
  base=$(basename "$entry")
  case "$base" in
    .|..) continue ;;
    .dev.vars) continue ;;
  esac
  ln -sfn "$entry" "$WORKDIR/$base"
done

DEV_VARS_SRC="$APP_DIR/.dev.vars.host"
if [ ! -f "$DEV_VARS_SRC" ] && [ -f "$APP_DIR/.dev.vars" ]; then
  DEV_VARS_SRC="$APP_DIR/.dev.vars"
fi

if [ -f "$DEV_VARS_SRC" ]; then
  grep -v '^BACKEND_BASE_URL=' "$DEV_VARS_SRC" > "$WORKDIR/.dev.vars" || true
else
  : > "$WORKDIR/.dev.vars"
fi
echo "BACKEND_BASE_URL=${BACKEND_BASE_URL}" >> "$WORKDIR/.dev.vars"

cd "$WORKDIR"

exec npx wrangler dev \
  --ip 0.0.0.0 \
  --port "$WRANGLER_PORT" \
  --inspector-port "$WRANGLER_INSPECTOR_PORT"
