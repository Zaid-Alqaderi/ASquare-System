# A Square Internal API

This directory is the independent ASP.NET Core Internal Backend. It does not
contain the Website Backend source, entities, migrations, database connection,
or storage credentials.

## Run and verify

```bash
dotnet restore backend/A.Square.InternalApi.slnx --locked-mode
dotnet build backend/A.Square.InternalApi.slnx --no-restore
dotnet test backend/A.Square.InternalApi.slnx --no-build --no-restore
```

The Internal database is code-first and migration-driven. Set
`ConnectionStrings:InternalDatabase` at runtime, or
`ASQUARE_INTERNAL_DATABASE` for EF design-time commands, then apply reviewed
migrations from `A.Square.InternalApi.Persistence`. The host never runs
`Database.Migrate()` automatically.

## Website boundary

`A.Square.InternalApi.WebsiteIntegration` calls the committed Website public
API over bounded HTTPS (`/api/v1/site`, departments, services, portfolio,
careers, and submission settings). The Internal facade exposes those reads under
`/api/internal/v1/website/*`. Website authoring, submission inbox/workflow,
Blob/Defender scanning, and email delivery remain Website-owned and fail closed
until the Website team publishes a matching contract.

## Chat and staff directory

Chat is Internal-owned and persisted in PostgreSQL. Active Chat participants
come from the `staff_directory_entries` projection, created by the
`AddStaffDirectory` migration and synchronized through the provider-neutral
`IStaffDirectorySource` port. Redis SignalR scale-out is optional for a
single-instance host and becomes mandatory when `SignalR:Required=true`.
