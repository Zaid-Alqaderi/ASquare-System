@echo off

set "ROOT=%~dp0.."
set "MFA_FRONTEND=%ROOT%\infrastructure\cloudflare\zero-trust-environment\mfa\frontend"
set "IDENTITY_FRONTEND=%ROOT%\infrastructure\cloudflare\zero-trust-environment\human-identity\frontend"

if not exist "%MFA_FRONTEND%\.env.local" if exist "%MFA_FRONTEND%\.env.example" (
    copy /y "%MFA_FRONTEND%\.env.example" "%MFA_FRONTEND%\.env.local" >nul
)

if not exist "%IDENTITY_FRONTEND%\.env.local" if exist "%IDENTITY_FRONTEND%\.env.example" (
    copy /y "%IDENTITY_FRONTEND%\.env.example" "%IDENTITY_FRONTEND%\.env.local" >nul
)

echo Starting A-Square development environment...

start "A-Square Backend :8080" cmd /k ^
cd /d "%ROOT%" ^& dotnet run --project src/A.Square.InternalSystem.Host --urls "http://localhost:8080;http://127.0.0.1:8080"

timeout /t 2 /nobreak >nul

start "Human Identity Worker :8787" cmd /k ^
cd /d "%ROOT%\infrastructure\cloudflare\zero-trust-environment\human-identity\worker" ^& npm run dev

start "MFA Frontend :3001" cmd /k ^
cd /d "%ROOT%\infrastructure\cloudflare\zero-trust-environment\mfa\frontend" ^& npm run dev

start "MFA Worker :8788" cmd /k ^
cd /d "%ROOT%\infrastructure\cloudflare\zero-trust-environment\mfa\worker" ^& npm run dev

start "Human Identity Frontend :3000" cmd /k ^
cd /d "%ROOT%\infrastructure\cloudflare\zero-trust-environment\human-identity\frontend" ^& npm run dev

start "Main Frontend :3002" cmd /k ^
cd /d "%ROOT%\frontend" ^& npm run dev
