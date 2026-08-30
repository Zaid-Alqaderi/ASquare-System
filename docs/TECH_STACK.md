# Technology and Package Policy

## Platform

- Backend: `A.Square.PublicApi` solution family
- Runtime: ASP.NET Core / .NET 10
- Architecture: modular monolith with separate Public and Internal Hosts
- Database: PostgreSQL through EF Core and Npgsql
- Public frontend: Next.js in `ASquare-Main-Website`
- Realtime chat: ASP.NET Core SignalR plus PostgreSQL persistence

## Runtime dependencies

The pinned public-backend baseline centrally manages these important direct versions:

| Package | Version | Purpose |
| --- | ---: | --- |
| `Azure.Identity` | 1.17.1 | Managed identity and Azure credentials |
| `Azure.Storage.Blobs` | 12.27.0 | Private quarantine Blob access |
| `Microsoft.AspNetCore.OpenApi` | 10.0.10 | OpenAPI generation |
| `Microsoft.Data.Sqlite` | 10.0.10 | Local transient submission-spool ledger |
| `Microsoft.EntityFrameworkCore` | 10.0.10 | ORM and DbContext foundation |
| `Microsoft.EntityFrameworkCore.Relational` | 10.0.10 | Relational EF infrastructure |
| `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore` | 10.0.10 | PostgreSQL readiness checks |
| `Microsoft.OpenApi` | 2.7.5 | OpenAPI document model |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 10.0.0 | PostgreSQL EF provider |
| `SixLabors.ImageSharp` | 3.1.12 | Bounded PNG/JPEG structural inspection |
| `SQLitePCLRaw.bundle_e_sqlite3` | 2.1.13 | Native SQLite runtime |
| `System.Threading.RateLimiting` | 9.0.10 | Public submission rate/concurrency controls |

The pinned central package file also contains `Microsoft.Extensions.Http`, `Microsoft.Extensions.Hosting.Abstractions`, and `Microsoft.Extensions.Options.ConfigurationExtensions` at `10.0.10`. The actual imported `Directory.Packages.props`, project files, and lockfiles are authoritative.

## Development and test dependencies

| Package/tool | Version | Purpose |
| --- | ---: | --- |
| `Microsoft.EntityFrameworkCore.Design` | 10.0.10 | EF design-time operations |
| `dotnet-ef` local tool | 10.0.10 | Migrations and model checks |
| `Microsoft.AspNetCore.Mvc.Testing` | 10.0.10 | In-process Host tests |
| `Microsoft.NET.Test.Sdk` | 17.14.1 | Test discovery/execution |
| `SSH.NET` | 2026.0.0 | Security-pinned Testcontainers dependency |
| `Testcontainers.PostgreSql` | 4.8.1 | Real disposable PostgreSQL integration tests |
| `xunit` | 2.9.3 | Test framework |
| `xunit.runner.visualstudio` | 3.1.4 | Test-platform integration |

## Package rules

- Use central package management and committed lockfiles.
- Preserve locked restore in CI.
- SignalR server functionality comes from `Microsoft.AspNetCore.App`; do not add a redundant server package.
- Do not add MediatR, AutoMapper, a generic repository, a message bus, Hangfire, Redis, or a second ORM by default.
- ImageSharp licensing eligibility must be reassessed if company revenue/licensing circumstances change.
- The existing PDF boundary is the minimal D-19 envelope validator. Do not add PdfPig or claim full PDF parsing without an approved decision.
- If chat runs on more than one Internal Host instance, add an approved realtime scale-out provider before production; in-memory SignalR fan-out is single-instance only.

## Infrastructure is not a NuGet dependency

PostgreSQL, Docker, Nginx/edge routing, Azure App Service/compute, Microsoft Entra ID, Azure Blob Storage, Defender for Storage, Event Hub, and any SignalR scale-out service are infrastructure components. Their live identifiers and credentials must come from environment configuration and managed identity, never source code.
