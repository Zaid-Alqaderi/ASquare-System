using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class ExtendMachineClientForSecretManagement : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "category",
            schema: "internal",
            table: "identity_machine_clients",
            type: "character varying(32)",
            maxLength: 32,
            nullable: false,
            defaultValue: "ApiKey");

        migrationBuilder.AddColumn<string>(
            name: "consumer",
            schema: "internal",
            table: "identity_machine_clients",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "created_by_employee_id",
            schema: "internal",
            table: "identity_machine_clients",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "description",
            schema: "internal",
            table: "identity_machine_clients",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "expires_at",
            schema: "internal",
            table: "identity_machine_clients",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "last_rotated_at",
            schema: "internal",
            table: "identity_machine_clients",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "last_rotated_by_employee_id",
            schema: "internal",
            table: "identity_machine_clients",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "notes",
            schema: "internal",
            table: "identity_machine_clients",
            type: "character varying(4000)",
            maxLength: 4000,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "row_version",
            schema: "internal",
            table: "identity_machine_clients",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<string>(
            name: "secret_prefix",
            schema: "internal",
            table: "identity_machine_client_credentials",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<int>(
            name: "version_number",
            schema: "internal",
            table: "identity_machine_client_credentials",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.CreateIndex(
            name: "ix_identity_machine_clients_category",
            schema: "internal",
            table: "identity_machine_clients",
            column: "category");

        migrationBuilder.AddCheckConstraint(
            name: "ck_identity_machine_clients_category",
            schema: "internal",
            table: "identity_machine_clients",
            sql: "category IN ('ApiKey', 'InternalWorker', 'Website')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_identity_machine_clients_category",
            schema: "internal",
            table: "identity_machine_clients");

        migrationBuilder.DropCheckConstraint(
            name: "ck_identity_machine_clients_category",
            schema: "internal",
            table: "identity_machine_clients");

        migrationBuilder.DropColumn(
            name: "category",
            schema: "internal",
            table: "identity_machine_clients");

        migrationBuilder.DropColumn(
            name: "consumer",
            schema: "internal",
            table: "identity_machine_clients");

        migrationBuilder.DropColumn(
            name: "created_by_employee_id",
            schema: "internal",
            table: "identity_machine_clients");

        migrationBuilder.DropColumn(
            name: "description",
            schema: "internal",
            table: "identity_machine_clients");

        migrationBuilder.DropColumn(
            name: "expires_at",
            schema: "internal",
            table: "identity_machine_clients");

        migrationBuilder.DropColumn(
            name: "last_rotated_at",
            schema: "internal",
            table: "identity_machine_clients");

        migrationBuilder.DropColumn(
            name: "last_rotated_by_employee_id",
            schema: "internal",
            table: "identity_machine_clients");

        migrationBuilder.DropColumn(
            name: "notes",
            schema: "internal",
            table: "identity_machine_clients");

        migrationBuilder.DropColumn(
            name: "row_version",
            schema: "internal",
            table: "identity_machine_clients");

        migrationBuilder.DropColumn(
            name: "secret_prefix",
            schema: "internal",
            table: "identity_machine_client_credentials");

        migrationBuilder.DropColumn(
            name: "version_number",
            schema: "internal",
            table: "identity_machine_client_credentials");
    }
}
