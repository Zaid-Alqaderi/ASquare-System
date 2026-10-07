@echo off
REM Start the full Internal System development stack (Docker Compose).
REM
REM   scripts\run-on-development.cmd
REM   scripts\run-on-development.cmd -d
REM   scripts\run-on-development.cmd --no-build
REM
REM macOS / Linux: ./scripts/run-on-development.sh
REM Stop: docker compose -f docker-compose.dev.yml down

setlocal EnableExtensions
cd /d "%~dp0.."

where docker >nul 2>&1
if errorlevel 1 (
  echo Docker is required. Install Docker Desktop and retry.
  exit /b 1
)

docker info >nul 2>&1
if errorlevel 1 (
  echo Docker daemon is not running. Start Docker Desktop and retry.
  exit /b 1
)

if not exist "docker-compose.dev.yml" (
  echo Missing docker-compose.dev.yml
  exit /b 1
)

set "BUILD_FLAG=--build"
set "ARGS="
:parse
if "%~1"=="" goto run
if /I "%~1"=="--no-build" (
  set "BUILD_FLAG="
  shift
  goto parse
)
set "ARGS=%ARGS% %~1"
shift
goto parse

:run
echo Starting A-Square Internal System ^(LOCAL DEV Compose only^)...
echo   Login     http://localhost:3000
echo   App       http://localhost:3002
echo   API       http://localhost:8080
echo   File      docker-compose.dev.yml  ^(not tunnel/production^)
echo   Order     postgres -^> backend healthy -^> workers -^> frontends
echo   Stop      scripts\stop-on-development.cmd
echo.

docker compose -f docker-compose.dev.yml up %BUILD_FLAG%%ARGS%
exit /b %ERRORLEVEL%
