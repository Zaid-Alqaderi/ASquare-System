using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddIdentityWorkers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "identity_workers",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                secret_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                disabled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_workers", x => x.id);
                table.CheckConstraint("ck_identity_workers_status", "status IN ('Active', 'Disabled')");
                table.CheckConstraint("ck_identity_workers_secret_hash", "secret_hash ~ '^[a-f0-9]{64}$'");
                table.CheckConstraint("ck_identity_workers_name", "btrim(name) <> ''");
            });

        migrationBuilder.CreateIndex(
            name: "ux_identity_workers_name",
            schema: "internal",
            table: "identity_workers",
            column: "name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_identity_workers_secret_hash",
            schema: "internal",
            table: "identity_workers",
            column: "secret_hash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "identity_workers",
            schema: "internal");
    }
}
