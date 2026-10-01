@echo off

set "ROOT=%~dp0.."
set "MFA_FRONTEND=%ROOT%\infrastructure\cloudflare\zero-trust-environment\mfa\frontend"
set "IDENTITY_FRONTEND=%ROOT%\infrastructure\cloudflare\zero-trust-environment\human-identity\frontend"
set "HI_WORKER=%ROOT%\infrastructure\cloudflare\zero-trust-environment\human-identity\worker"
set "MFA_WORKER=%ROOT%\infrastructure\cloudflare\zero-trust-environment\mfa\worker"
set "MACHINE_WORKER=%ROOT%\infrastructure\cloudflare\zero-trust-environment\machine-identity\worker"
set "DEV_COMPOSE=%ROOT%\docker\development\docker-compose.yml"
set "DEV_DB_ENV=%ROOT%\docker\development\.env"
set "ROOT_ENV=%ROOT%\.env"

if not exist "%MFA_FRONTEND%\.dev.vars" if exist "%MFA_FRONTEND%\.dev.vars.example" (
    copy /y "%MFA_FRONTEND%\.dev.vars.example" "%MFA_FRONTEND%\.dev.vars" >nul
)

if not exist "%IDENTITY_FRONTEND%\.env.local" if exist "%IDENTITY_FRONTEND%\.env.example" (
    copy /y "%IDENTITY_FRONTEND%\.env.example" "%IDENTITY_FRONTEND%\.env.local" >nul
)

if not exist "%HI_WORKER%\.dev.vars" if exist "%HI_WORKER%\.dev.vars.example" (
    copy /y "%HI_WORKER%\.dev.vars.example" "%HI_WORKER%\.dev.vars" >nul
)

if not exist "%MFA_WORKER%\.dev.vars" if exist "%MFA_WORKER%\.dev.vars.example" (
    copy /y "%MFA_WORKER%\.dev.vars.example" "%MFA_WORKER%\.dev.vars" >nul
)

if not exist "%MACHINE_WORKER%\.dev.vars" if exist "%MACHINE_WORKER%\.dev.vars.example" (
    copy /y "%MACHINE_WORKER%\.dev.vars.example" "%MACHINE_WORKER%\.dev.vars" >nul
)

if not exist "%DEV_DB_ENV%" if exist "%ROOT%\docker\development\.env.example" (
    copy /y "%ROOT%\docker\development\.env.example" "%DEV_DB_ENV%" >nul
)

if not exist "%ROOT_ENV%" (
    echo ERROR: Missing "%ROOT_ENV%". Create it from .env.example and configure the Development database connection.
    exit /b 1
)

if not exist "%DEV_DB_ENV%" (
    echo ERROR: Missing "%DEV_DB_ENV%".
    exit /b 1
)

docker info >nul 2>&1
if errorlevel 1 (
    if not exist "%ProgramFiles%\Docker\Docker\Docker Desktop.exe" (
        echo ERROR: Docker is not running and Docker Desktop was not found.
        exit /b 1
    )

    echo Starting Docker Desktop...
    start "" /min "%ProgramFiles%\Docker\Docker\Docker Desktop.exe"
    call :wait_for_docker
    if errorlevel 1 (
        echo ERROR: Docker did not become ready within 120 seconds.
        exit /b 1
    )
)

echo Starting Development PostgreSQL...
docker compose -f "%DEV_COMPOSE%" --env-file "%DEV_DB_ENV%" up -d
if errorlevel 1 (
    echo ERROR: Development PostgreSQL failed to start.
    exit /b 1
)

call :load_root_env
set "DOTNET_ENVIRONMENT=Development"

echo Applying Development database migrations...
dotnet run --project "%ROOT%\src\Tools\A.Square.InternalSystem.Bootstrap.Cli" -- migrate --confirm-dev-migrate
if errorlevel 1 (
    echo ERROR: Development database migration failed.
    exit /b 1
)

echo Starting A-Square development environment...
echo Ensure WORKER_SECRET_KEY is set in each worker .dev.vars.
echo Dev seed login: a2mby@a-square.org / 12345678 ^(MFA enrollment required before challenge succeeds^).

call :port_is_listening 5080
if errorlevel 1 (
    start "A-Square Backend :5080" cmd /k ^
    cd /d "%ROOT%" ^& set ASPNETCORE_ENVIRONMENT=Development^& dotnet run --project src/A.Square.InternalSystem.Host --urls "http://127.0.0.1:5080"
) else (
    echo Backend already running on :5080; leaving it alone.
)

powershell.exe -NoProfile -NonInteractive -Command "Start-Sleep -Seconds 2"

call :port_is_listening 8787
if errorlevel 1 (
    start "Human Identity Worker :8787" cmd /k ^
    cd /d "%HI_WORKER%" ^& npm run dev
) else (
    echo Human Identity Worker already running on :8787; leaving it alone.
)

call :port_is_listening 3001
if errorlevel 1 (
    start "MFA Frontend :3001" cmd /k ^
    cd /d "%MFA_FRONTEND%" ^& npm run dev
) else (
    echo MFA Frontend already running on :3001; leaving it alone.
)

call :port_is_listening 8788
if errorlevel 1 (
    start "MFA Worker :8788" cmd /k ^
    cd /d "%MFA_WORKER%" ^& npm run dev
) else (
    echo MFA Worker already running on :8788; leaving it alone.
)

call :port_is_listening 8789
if errorlevel 1 (
    start "Machine Identity Worker :8789" cmd /k ^
    cd /d "%MACHINE_WORKER%" ^& npm run dev
) else (
    echo Machine Identity Worker already running on :8789; leaving it alone.
)

call :port_is_listening 3000
if errorlevel 1 (
    start "Human Identity Frontend :3000" cmd /k ^
    cd /d "%IDENTITY_FRONTEND%" ^& npm run dev
) else (
    echo Human Identity Frontend already running on :3000; leaving it alone.
)

call :port_is_listening 3002
if errorlevel 1 (
    start "Main Frontend :3002" cmd /k ^
    cd /d "%ROOT%\frontend" ^& npm run dev
) else (
    echo Main Frontend already running on :3002; leaving it alone.
)

exit /b 0

:wait_for_docker
for /l %%I in (1,1,60) do (
    docker info >nul 2>&1 && exit /b 0
    powershell.exe -NoProfile -NonInteractive -Command "Start-Sleep -Seconds 2"
)
exit /b 1

:load_root_env
for /f "usebackq eol=# tokens=1,* delims==" %%A in ("%ROOT_ENV%") do set "%%A=%%B"
exit /b 0

:port_is_listening
powershell.exe -NoProfile -NonInteractive -Command "if (Get-NetTCPConnection -State Listen -LocalPort %~1 -ErrorAction SilentlyContinue) { exit 0 } else { exit 1 }"
exit /b %errorlevel%
