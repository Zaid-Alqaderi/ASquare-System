using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddProjectOwnershipAndArchiving : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "archived_at",
            schema: "internal",
            table: "projects",
            type: "timestamp with time zone",
            nullable: true);

        // The table is empty in every environment today (confirmed before generating this migration), so no
        // default value is carried on this NOT NULL column — there is nothing to backfill and no placeholder guid
        // should linger as a column default for future inserts to silently fall back to.
        migrationBuilder.AddColumn<Guid>(
            name: "created_by",
            schema: "internal",
            table: "projects",
            type: "uuid",
            nullable: false);

        migrationBuilder.AddColumn<Guid>(
            name: "department_id",
            schema: "internal",
            table: "projects",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_projects_archived_at",
            schema: "internal",
            table: "projects",
            column: "archived_at");

        migrationBuilder.CreateIndex(
            name: "ix_projects_created_by",
            schema: "internal",
            table: "projects",
            column: "created_by");

        migrationBuilder.CreateIndex(
            name: "ix_projects_department_id",
            schema: "internal",
            table: "projects",
            column: "department_id");

        migrationBuilder.AddForeignKey(
            name: "fk_projects_created_by",
            schema: "internal",
            table: "projects",
            column: "created_by",
            principalSchema: "internal",
            principalTable: "employees",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_projects_department",
            schema: "internal",
            table: "projects",
            column: "department_id",
            principalSchema: "internal",
            principalTable: "departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_projects_created_by",
            schema: "internal",
            table: "projects");

        migrationBuilder.DropForeignKey(
            name: "fk_projects_department",
            schema: "internal",
            table: "projects");

        migrationBuilder.DropIndex(
            name: "ix_projects_archived_at",
            schema: "internal",
            table: "projects");

        migrationBuilder.DropIndex(
            name: "ix_projects_created_by",
            schema: "internal",
            table: "projects");

        migrationBuilder.DropIndex(
            name: "ix_projects_department_id",
            schema: "internal",
            table: "projects");

        migrationBuilder.DropColumn(
            name: "archived_at",
            schema: "internal",
            table: "projects");

        migrationBuilder.DropColumn(
            name: "created_by",
            schema: "internal",
            table: "projects");

        migrationBuilder.DropColumn(
            name: "department_id",
            schema: "internal",
            table: "projects");
    }
}
