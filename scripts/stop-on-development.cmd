@echo off
REM Stop the Internal System LOCAL DEV stack.
REM
REM   scripts\stop-on-development.cmd
REM macOS / Linux: ./scripts/stop-on-development.sh

setlocal EnableExtensions
cd /d "%~dp0.."

if not exist "docker-compose.dev.yml" (
  echo Missing docker-compose.dev.yml
  exit /b 1
)

docker compose -f docker-compose.dev.yml down
exit /b %ERRORLEVEL%
