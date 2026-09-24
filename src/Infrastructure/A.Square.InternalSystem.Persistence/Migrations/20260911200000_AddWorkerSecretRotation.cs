using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddWorkerSecretRotation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "previous_secret_expires_at",
            schema: "internal",
            table: "identity_workers",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "previous_secret_hash",
            schema: "internal",
            table: "identity_workers",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_identity_workers_previous_secret_hash",
            schema: "internal",
            table: "identity_workers",
            sql: "previous_secret_hash IS NULL OR previous_secret_hash ~ '^[a-f0-9]{64}$'");

        migrationBuilder.AddCheckConstraint(
            name: "ck_identity_workers_previous_secret",
            schema: "internal",
            table: "identity_workers",
            sql: "(previous_secret_hash IS NULL) = (previous_secret_expires_at IS NULL)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_identity_workers_previous_secret",
            schema: "internal",
            table: "identity_workers");

        migrationBuilder.DropCheckConstraint(
            name: "ck_identity_workers_previous_secret_hash",
            schema: "internal",
            table: "identity_workers");

        migrationBuilder.DropColumn(
            name: "previous_secret_hash",
            schema: "internal",
            table: "identity_workers");

        migrationBuilder.DropColumn(
            name: "previous_secret_expires_at",
            schema: "internal",
            table: "identity_workers");
    }
}
