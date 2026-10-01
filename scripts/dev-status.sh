#!/bin/bash
# Polls every ASquare Internal System service and prints one status table.
# Safe to run on its own, any time (e.g. `./scripts/dev-status.sh`).
# Main website status lives in ASquare-Main-Website/scripts/dev-status.sh.

NAMES=(
  "Internal backend (.NET)"
  "Internal frontend"
  "Human-identity frontend"
  "MFA frontend"
  "Human-identity worker"
  "MFA worker"
  "Machine-identity worker"
)
URLS=(
  "http://localhost:8080/api/v1/me"
  "http://localhost:3002/"
  "http://localhost:3000/"
  "http://localhost:3001/"
  "http://localhost:8787/"
  "http://localhost:8788/"
  "http://localhost:8789/"
)

# Give slower starters (Next.js Turbopack cold start, wrangler, dotnet run) a moment, unless
# the caller already waited (SKIP_WAIT=1 ./scripts/dev-status.sh for an immediate check).
if [ -z "${SKIP_WAIT:-}" ]; then
  echo "Waiting for services to come up..."
  sleep 8
fi

printf "\n%-28s %-38s %s\n" "SERVICE" "URL" "STATUS"
printf "%-28s %-38s %s\n" "----------------------------" "--------------------------------------" "------"
down=0
for i in "${!NAMES[@]}"; do
  code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 3 "${URLS[$i]}" 2>/dev/null)
  if [ -z "$code" ] || [ "$code" = "000" ]; then
    status="DOWN"
    down=$((down + 1))
  else
    status="up (HTTP $code)"
  fi
  printf "%-28s %-38s %s\n" "${NAMES[$i]}" "${URLS[$i]}" "$status"
done

echo
echo "Internal system:  http://localhost:3002"
echo "Login (identity): http://localhost:3000"

if [ "$down" -gt 0 ]; then
  echo
  echo "$down service(s) still down. Check that tab's log, or re-run this script after they finish starting."
fi
