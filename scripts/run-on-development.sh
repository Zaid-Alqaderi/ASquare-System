#!/usr/bin/env sh
# Start the full Internal System development stack (Docker Compose).
#
#   ./scripts/run-on-development.sh
#   ./scripts/run-on-development.sh -d          # detached
#   ./scripts/run-on-development.sh --no-build  # skip --build
#
# Windows (cmd): scripts\run-on-development.cmd
# Stop: docker compose -f docker-compose.dev.yml down

set -eu

ROOT="$(CDPATH= cd -- "$(dirname "$0")/.." && pwd)"
COMPOSE_FILE="$ROOT/docker-compose.dev.yml"

if ! command -v docker >/dev/null 2>&1; then
  echo "Docker is required. Install Docker Desktop and retry." >&2
  exit 1
fi

if ! docker info >/dev/null 2>&1; then
  echo "Docker daemon is not running. Start Docker Desktop and retry." >&2
  exit 1
fi

if [ ! -f "$COMPOSE_FILE" ]; then
  echo "Missing $COMPOSE_FILE" >&2
  exit 1
fi

BUILD_FLAG=--build
ARGS=
for arg in "$@"; do
  if [ "$arg" = "--no-build" ]; then
    BUILD_FLAG=
  else
    ARGS="$ARGS $arg"
  fi
done

echo "Starting A-Square Internal System (LOCAL DEV Compose only)..."
echo "  Login     http://localhost:3000"
echo "  App       http://localhost:3002"
echo "  API       http://localhost:8080"
echo "  File      docker-compose.dev.yml  (not tunnel/production)"
echo "  Order     postgres → backend healthy → workers → frontends"
echo "  Stop      docker compose -f docker-compose.dev.yml down"
echo

cd "$ROOT"
# shellcheck disable=SC2086
exec docker compose -f "$COMPOSE_FILE" up $BUILD_FLAG $ARGS
