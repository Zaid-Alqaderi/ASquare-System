# Technology and Package Policy

## Platform

- Internal backend: `A.Square.InternalApi` solution family; Website-owned public API remains in `ASquare-Main-Website`
- Runtime: ASP.NET Core / .NET 10
- Architecture: modular monolith with separate Public and Internal Hosts
- Databases: separate PostgreSQL databases per backend, each code-first through EF Core/Npgsql with its own migration stream
- Public frontend: Next.js in `ASquare-Main-Website`
- Realtime chat: ASP.NET Core SignalR plus PostgreSQL persistence

## Runtime dependencies

The two repositories centrally manage these important direct versions (the
Website package file is external; the Internal package file is authoritative for
this repository):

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

The central package files also contain `Microsoft.Extensions.Http`,
`Microsoft.Extensions.Hosting.Abstractions`, and
`Microsoft.Extensions.Options.ConfigurationExtensions` at `10.0.10`. The
Internal `Directory.Packages.props`, project files, and lockfiles are
authoritative here; Website package changes belong in the Website repository.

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
- SignalR server functionality comes from `Microsoft.AspNetCore.App`; the
  optional Redis scale-out adapter is enabled only when configured.
- Do not add MediatR, AutoMapper, a generic repository, a message bus, Hangfire,
  or a second ORM by default. Redis is permitted only as the configured SignalR
  scale-out provider.
- ImageSharp licensing eligibility must be reassessed if company revenue/licensing circumstances change.
- The existing PDF boundary is the minimal D-19 envelope validator. Do not add PdfPig or claim full PDF parsing without an approved decision.
- If chat runs on more than one Internal Host instance, configure the Redis
  SignalR provider and set `SignalR:Required=true`; in-memory fan-out remains
  single-instance only.

## Infrastructure is not a NuGet dependency

PostgreSQL, Docker, Nginx/edge routing, Azure App Service/compute, Microsoft Entra ID, Azure Blob Storage, Defender for Storage, Event Hub, and any SignalR scale-out service are infrastructure components. Their live identifiers and credentials must come from environment configuration and managed identity, never source code.
