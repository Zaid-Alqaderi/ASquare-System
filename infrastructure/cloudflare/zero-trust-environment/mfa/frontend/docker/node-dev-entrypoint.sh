#!/bin/sh
# Seed Linux node_modules into the named volume on first start, then run the command.
set -eu

if [ ! -d /app/node_modules/.bin ] && [ -d /opt/node_modules/.bin ]; then
  echo "Seeding /app/node_modules from image cache..."
  mkdir -p /app/node_modules
  cp -a /opt/node_modules/. /app/node_modules/
fi

if [ ! -d /app/node_modules/.bin ]; then
  echo "node_modules missing; running npm ci..."
  npm ci
fi

exec "$@"
