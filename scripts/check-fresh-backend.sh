#!/usr/bin/env bash
# Warns when the backend running on --port is older than the source on disk, or when the built DLL is stale.
#
# This exists because of a recurring mistake in agent sessions on this repo: editing backend code, then testing
# against an API process that was started before the edit (or worse, a raw `dotnet <dll>` fallback used to dodge a
# transient build error, which never rebuilds). The symptom looks like a feature bug ("this isn't working") when it
# is actually a stale process. Run this before trusting a "still broken" report against a long-running local API.
#
# Usage: scripts/check-fresh-backend.sh [port]   (default port 8080)
set -euo pipefail
cd "$(dirname "$0")/.."

port="${1:-8080}"
dll="src/A.Square.InternalSystem.Host/bin/Debug/net10.0/A.Square.InternalSystem.Host.dll"
newest_source=$(find src -name '*.cs' -not -path '*/obj/*' -not -path '*/bin/*' -newer "$dll" 2>/dev/null | head -1)

status=0

if [ ! -f "$dll" ]; then
  echo "WARN: $dll does not exist yet. Build before starting the API: dotnet build src/A.Square.InternalSystem.Host"
  status=1
elif [ -n "$newest_source" ]; then
  echo "WARN: $newest_source is newer than the built DLL. Rebuild before starting/restarting the API, or 'dotnet run' will pick it up automatically."
  status=1
fi

pid=$(lsof -tiTCP:"$port" -sTCP:LISTEN 2>/dev/null | head -1 || true)
if [ -z "$pid" ]; then
  echo "No process listening on port $port. Nothing further to check."
  exit "$status"
fi

# macOS ps: lstart is the process start time as a parseable date string.
started_epoch=$(ps -o lstart= -p "$pid" | xargs -I{} date -j -f "%a %b %d %T %Y" "{}" "+%s" 2>/dev/null || echo 0)
dll_epoch=$(stat -f "%m" "$dll" 2>/dev/null || echo 0)

echo "Port $port: PID $pid, started $(ps -o lstart= -p "$pid" 2>/dev/null | xargs)"
if [ "$started_epoch" -gt 0 ] && [ "$dll_epoch" -gt "$started_epoch" ]; then
  echo "WARN: the built DLL is newer than the running process's start time. It is serving OLD code — restart it:"
  echo "  kill $pid; dotnet run --project src/A.Square.InternalSystem.Host --urls http://localhost:$port"
  status=1
fi

if [ "$status" -eq 0 ]; then
  echo "OK: DLL is up to date with source, and the running process started after the current DLL was built."
fi
exit "$status"
