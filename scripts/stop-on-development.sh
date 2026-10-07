#!/usr/bin/env sh
# Stop the Internal System LOCAL DEV stack.
#
#   ./scripts/stop-on-development.sh
# Windows: scripts\stop-on-development.cmd

set -eu

ROOT="$(CDPATH= cd -- "$(dirname "$0")/.." && pwd)"
COMPOSE_FILE="$ROOT/docker-compose.dev.yml"

cd "$ROOT"
exec docker compose -f "$COMPOSE_FILE" down
