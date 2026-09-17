#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
FRONTEND_DIR="$ROOT_DIR/frontend"
ARTIFACT_ROOT="$ROOT_DIR/output/playwright"
RUN_ID="$(date -u +%Y%m%dT%H%M%SZ)"
ARTIFACT_DIR="$ARTIFACT_ROOT/six-features/$RUN_ID"
RUNTIME_DIR="$(mktemp -d "${TMPDIR:-/tmp}/asquare-six-features.XXXXXX")"
FIXTURE_PORT="${FIXTURE_PORT:-5051}"
FRONTEND_PORT="${FRONTEND_PORT:-3100}"
SOURCE_REF="origin/main"
EXPECTED_SOURCE_COMMIT="d44a5090e0eabc91977ec86b724d238229d529a8"
LEGACY_SOURCE_REF="origin/a-square-internal-system"
EXPECTED_LEGACY_SOURCE_COMMIT="22680835129cc5fb215967cd3beb147afe3a9775"
TARGET_BRANCH="ghaith"
PWCLI="${PWCLI:-/Users/alex/.codex/skills/playwright/scripts/playwright_cli.sh}"
PW_SESSION="six-features-${RUN_ID}"
CHECK_FAILURES=0
FLOW_STATUS=0
FIXTURE_PID=""
FRONTEND_PID=""

mkdir -p "$ARTIFACT_DIR"

cleanup() {
  local exit_status=$?
  if [[ -n "$FRONTEND_PID" ]] && kill -0 "$FRONTEND_PID" 2>/dev/null; then
    kill "$FRONTEND_PID" 2>/dev/null || true
    wait "$FRONTEND_PID" 2>/dev/null || true
  fi
  if [[ -n "$FIXTURE_PID" ]] && kill -0 "$FIXTURE_PID" 2>/dev/null; then
    kill "$FIXTURE_PID" 2>/dev/null || true
    wait "$FIXTURE_PID" 2>/dev/null || true
  fi
  rm -rf "$RUNTIME_DIR"
  exit "$exit_status"
}
trap cleanup EXIT

run_check() {
  local name="$1"
  shift
  local output_file="$ARTIFACT_DIR/${name}.log"
  printf 'Running %s\n' "$name"
  if "$@" >"$output_file" 2>&1; then
    printf 'PASS %s\n' "$name"
  else
    printf 'FAIL %s (see %s)\n' "$name" "$output_file"
    CHECK_FAILURES=$((CHECK_FAILURES + 1))
  fi
}

run_dotnet() {
  # The source-of-truth global.json requests the CI SDK (10.0.400). This host
  # has 10.0.302, so run from /tmp to use the installed SDK without changing
  # the repository's pinned global.json.
  (cd /tmp && dotnet "$@")
}

if ! command -v npx >/dev/null 2>&1; then
  printf 'ERROR: npx is required for the Playwright CLI wrapper.\n' >&2
  exit 1
fi

node_version="$(node --version 2>/dev/null || true)"
npm_version="$(npm --version 2>/dev/null || true)"
node_major="${node_version#v}"
node_major="${node_major%%.*}"
npm_major="${npm_version%%.*}"
printf 'Node %s; npm %s\n' "$node_version" "$npm_version" | tee "$ARTIFACT_DIR/preflight.log"
if [[ "$node_major" != "24" || "$npm_major" != "11" ]]; then
  printf 'WARNING: project policy is Node >=24 <25 and npm >=11 <12; this run continues with the installed runtime.\n' | tee -a "$ARTIFACT_DIR/preflight.log"
fi

current_branch="$(git -C "$ROOT_DIR" branch --show-current)"
source_commit="$(git -C "$ROOT_DIR" rev-parse "$SOURCE_REF" 2>/dev/null || true)"
legacy_source_commit="$(git -C "$ROOT_DIR" rev-parse "$LEGACY_SOURCE_REF" 2>/dev/null || true)"
target_commit="$(git -C "$ROOT_DIR" rev-parse HEAD)"
source_tree="$(git -C "$ROOT_DIR" rev-parse "${SOURCE_REF}^{tree}" 2>/dev/null || true)"
legacy_source_tree="$(git -C "$ROOT_DIR" rev-parse "${LEGACY_SOURCE_REF}^{tree}" 2>/dev/null || true)"
printf 'Branch: %s\nTarget commit: %s\nSource ref: %s\nSource commit: %s\nSource tree: %s\nLegacy source ref: %s\nLegacy source commit: %s\nLegacy source tree: %s\n' "$current_branch" "$target_commit" "$SOURCE_REF" "$source_commit" "$source_tree" "$LEGACY_SOURCE_REF" "$legacy_source_commit" "$legacy_source_tree" | tee -a "$ARTIFACT_DIR/preflight.log"
if [[ "$current_branch" != "$TARGET_BRANCH" ]]; then
  printf 'ERROR: expected target branch %s, found %s.\n' "$TARGET_BRANCH" "$current_branch" >&2
  exit 1
fi
if [[ "$source_commit" != "$EXPECTED_SOURCE_COMMIT" ]]; then
  printf 'ERROR: source ref changed: expected %s, found %s.\n' "$EXPECTED_SOURCE_COMMIT" "$source_commit" >&2
  exit 1
fi
if [[ "$legacy_source_commit" != "$EXPECTED_LEGACY_SOURCE_COMMIT" ]]; then
  printf 'ERROR: legacy source ref changed: expected %s, found %s.\n' "$EXPECTED_LEGACY_SOURCE_COMMIT" "$legacy_source_commit" >&2
  exit 1
fi
run_check source-documents-synchronized git diff --quiet "$SOURCE_REF" -- docs/internal-system documentation features
run_check canonical-repository-layout bash -c 'test ! -f "$1/backend/A.Square.InternalApi.slnx" && test ! -f "$1/backend/src/A.Square.InternalApi.Persistence/InternalPersistenceContracts.cs"' _ "$ROOT_DIR"

if [[ ! -d "$FRONTEND_DIR/node_modules" ]]; then
  run_check frontend-dependencies npm ci --prefix "$FRONTEND_DIR" --ignore-scripts
fi
if [[ ! -f "$PWCLI" ]]; then
  printf 'ERROR: Playwright wrapper not found at %s.\n' "$PWCLI" >&2
  exit 1
fi

if command -v lsof >/dev/null 2>&1; then
  for port in "$FIXTURE_PORT" "$FRONTEND_PORT"; do
    if lsof -nP -iTCP:"$port" -sTCP:LISTEN | tail -n +2 | grep -q .; then
      printf 'ERROR: port %s is already in use; refusing to terminate an unrelated process.\n' "$port" >&2
      exit 1
    fi
  done
fi

run_check frontend-build npm run build --prefix "$FRONTEND_DIR"
run_check dotnet-tool-restore run_dotnet tool restore --tool-manifest "$ROOT_DIR/.config/dotnet-tools.json"
run_check main-restore run_dotnet restore "$ROOT_DIR/A.Square.InternalSystem.slnx" --locked-mode
run_check main-release-build run_dotnet build "$ROOT_DIR/A.Square.InternalSystem.slnx" --configuration Release --no-restore
run_check main-full-tests run_dotnet test "$ROOT_DIR/A.Square.InternalSystem.slnx" --configuration Release --no-build -p:IsTestingPlatformApplication=false

PORT="$FIXTURE_PORT" node "$ROOT_DIR/scripts/fixtures/internal-api.mjs" >"$ARTIFACT_DIR/fixture.log" 2>&1 &
FIXTURE_PID=$!
for attempt in $(seq 1 60); do
  if curl -fsS "http://127.0.0.1:${FIXTURE_PORT}/__fixture/health" >"$RUNTIME_DIR/fixture-health" 2>/dev/null; then break; fi
  if [[ "$attempt" == 60 ]]; then
    printf 'ERROR: fixture API did not become ready.\n' >&2
    exit 1
  fi
  sleep 0.25
done

(cd "$FRONTEND_DIR" && \
  NEXT_PUBLIC_INTERNAL_API_BASE_URL="http://127.0.0.1:${FIXTURE_PORT}" \
  NEXT_PUBLIC_INTERNAL_DEPARTMENT_IDS='{"marketing":"11111111-1111-4111-8111-111111111111","it":"11111111-1111-4111-8111-111111111111","events":"11111111-1111-4111-8111-111111111111"}' \
  NEXT_TELEMETRY_DISABLED=1 \
  npm run dev -- -p "$FRONTEND_PORT") >"$ARTIFACT_DIR/frontend.log" 2>&1 &
FRONTEND_PID=$!
for attempt in $(seq 1 120); do
  if curl -fsS "http://127.0.0.1:${FRONTEND_PORT}/overview/dashboard" >"$RUNTIME_DIR/frontend-health" 2>/dev/null; then break; fi
  if [[ "$attempt" == 120 ]]; then
    printf 'ERROR: frontend did not become ready.\n' >&2
    exit 1
  fi
  sleep 0.25
done

cd "$RUNTIME_DIR"
printf 'Starting Playwright session %s\n' "$PW_SESSION"
if ! bash "$PWCLI" --session "$PW_SESSION" open "http://localhost:${FRONTEND_PORT}/overview/dashboard" >"$ARTIFACT_DIR/playwright-open.log" 2>&1; then
  FLOW_STATUS=1
fi
bash "$PWCLI" --session "$PW_SESSION" snapshot >"$ARTIFACT_DIR/initial.snapshot" 2>&1 || true
flow_code="$(< "$ROOT_DIR/scripts/playwright/six-features-flow.js")"
flow_code="${flow_code//__PW_ARTIFACT_DIR__/$ARTIFACT_DIR}"
flow_code="async page => {
${flow_code}
}"
if ! PW_ARTIFACT_DIR="$ARTIFACT_DIR" PW_UPLOAD_FILE="$ROOT_DIR/scripts/fixtures/chat.txt" bash "$PWCLI" --session "$PW_SESSION" run-code "$flow_code" >"$ARTIFACT_DIR/flow.log" 2>&1; then
  FLOW_STATUS=1
fi
bash "$PWCLI" --session "$PW_SESSION" snapshot >"$ARTIFACT_DIR/final.snapshot" 2>&1 || true
bash "$PWCLI" --session "$PW_SESSION" console >"$ARTIFACT_DIR/console.log" 2>&1 || true
bash "$PWCLI" --session "$PW_SESSION" requests >"$ARTIFACT_DIR/network.log" 2>&1 || true
bash "$PWCLI" --session "$PW_SESSION" close >"$ARTIFACT_DIR/playwright-close.log" 2>&1 || true

if [[ "$FLOW_STATUS" == 0 && "$CHECK_FAILURES" == 0 ]]; then
  overall_status='PASS'
else
  overall_status='FAIL'
fi
printf '%s\n' \
  '# Six-feature verification run' \
  '' \
  "- Overall: **$overall_status**" \
  "- Run: \`$RUN_ID\`" \
  "- Target branch: \`$current_branch\`" \
  "- Target commit: \`$target_commit\`" \
  "- Source ref: \`$SOURCE_REF\`" \
  "- Source commit: \`$source_commit\`" \
  "- Fixture: \`http://127.0.0.1:$FIXTURE_PORT\`" \
  "- Frontend: \`http://localhost:$FRONTEND_PORT\`" \
  "- Backend/build check failures: \`$CHECK_FAILURES\`" \
  "- Browser flow status: \`$FLOW_STATUS\`" \
  '- Live Entra/provider verification: blocked unless runtime configuration is supplied' \
  "- Legacy source ref: \`$LEGACY_SOURCE_REF\` at \`$legacy_source_commit\`" \
  '' \
  'Artifacts in this directory include root-solution build/test logs, fixture/frontend logs, Playwright snapshots, screenshots, console output, network output, and the browser flow result.' \
  >"$ARTIFACT_DIR/summary.md"
printf 'Artifacts: %s\n' "$ARTIFACT_DIR"
if [[ "$overall_status" != 'PASS' ]]; then
  exit 1
fi
