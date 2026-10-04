#!/bin/sh
# Development Host entrypoint: force container DNS for Postgres/ClamAV, then run the Host.
# Process env wins over repo-root `.env` (LocalDotEnv does not override existing variables).
set -eu

cd /workspace

export ASPNETCORE_ENVIRONMENT="${ASPNETCORE_ENVIRONMENT:-Development}"
export FileStorage__Scanner__Host="${FileStorage__Scanner__Host:-clamav}"
export FileStorage__Scanner__Port="${FileStorage__Scanner__Port:-3310}"
export DOTNET_USE_POLLING_FILE_WATCHER="${DOTNET_USE_POLLING_FILE_WATCHER:-1}"

if [ -n "${POSTGRES_USER:-}" ] && [ -n "${POSTGRES_PASSWORD:-}" ]; then
  export ConnectionStrings__InternalDatabase="Host=postgres;Port=5432;Database=${POSTGRES_DB:-a_square_internal_dev};Username=${POSTGRES_USER};Password=${POSTGRES_PASSWORD}"
fi

if [ "$#" -gt 0 ]; then
  exec "$@"
fi

exec dotnet run \
  --project src/A.Square.InternalSystem.Host \
  --no-launch-profile \
  --urls "http://0.0.0.0:8080"
