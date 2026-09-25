@echo off

set "ROOT=%~dp0.."
set "MFA_FRONTEND=%ROOT%\infrastructure\cloudflare\zero-trust-environment\mfa\frontend"
set "IDENTITY_FRONTEND=%ROOT%\infrastructure\cloudflare\zero-trust-environment\human-identity\frontend"
set "HI_WORKER=%ROOT%\infrastructure\cloudflare\zero-trust-environment\human-identity\worker"
set "MFA_WORKER=%ROOT%\infrastructure\cloudflare\zero-trust-environment\mfa\worker"
set "MACHINE_WORKER=%ROOT%\infrastructure\cloudflare\zero-trust-environment\machine-identity\worker"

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

echo Starting A-Square development environment...
echo Ensure WORKER_SECRET_KEY is set in each worker .dev.vars and MFA_PENDING_PUBLIC_KEY in the MFA worker.
echo Dev seed login: a2mby@a-square.org / 12345678 ^(MFA enrollment required before challenge succeeds^).

start "A-Square Backend :8080" cmd /k ^
cd /d "%ROOT%" ^& set ASPNETCORE_ENVIRONMENT=Development^& dotnet run --project src/A.Square.InternalSystem.Host --urls "http://localhost:8080;http://127.0.0.1:8080"

timeout /t 2 /nobreak >nul

start "Human Identity Worker :8787" cmd /k ^
cd /d "%HI_WORKER%" ^& npm run dev

start "MFA Frontend :3001" cmd /k ^
cd /d "%MFA_FRONTEND%" ^& npm run dev

start "MFA Worker :8788" cmd /k ^
cd /d "%MFA_WORKER%" ^& npm run dev

start "Machine Identity Worker :8789" cmd /k ^
cd /d "%MACHINE_WORKER%" ^& npm run dev

start "Human Identity Frontend :3000" cmd /k ^
cd /d "%IDENTITY_FRONTEND%" ^& npm run dev

start "Main Frontend :3002" cmd /k ^
cd /d "%ROOT%\frontend" ^& npm run dev
