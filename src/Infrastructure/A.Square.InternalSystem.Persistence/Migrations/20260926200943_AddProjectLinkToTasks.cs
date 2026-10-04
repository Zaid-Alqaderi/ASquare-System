using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddProjectLinkToTasks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "column_id",
            schema: "internal",
            table: "tasks",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "position",
            schema: "internal",
            table: "tasks",
            type: "double precision",
            nullable: true,
            defaultValue: 0.0);

        migrationBuilder.AddColumn<Guid>(
            name: "project_id",
            schema: "internal",
            table: "tasks",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_tasks_column_id",
            schema: "internal",
            table: "tasks",
            column: "column_id");

        migrationBuilder.CreateIndex(
            name: "ix_tasks_project_id",
            schema: "internal",
            table: "tasks",
            column: "project_id");

        migrationBuilder.AddForeignKey(
            name: "fk_tasks_column",
            schema: "internal",
            table: "tasks",
            column: "column_id",
            principalSchema: "internal",
            principalTable: "project_board_columns",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_tasks_project",
            schema: "internal",
            table: "tasks",
            column: "project_id",
            principalSchema: "internal",
            principalTable: "projects",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_tasks_column",
            schema: "internal",
            table: "tasks");

        migrationBuilder.DropForeignKey(
            name: "fk_tasks_project",
            schema: "internal",
            table: "tasks");

        migrationBuilder.DropIndex(
            name: "ix_tasks_column_id",
            schema: "internal",
            table: "tasks");

        migrationBuilder.DropIndex(
            name: "ix_tasks_project_id",
            schema: "internal",
            table: "tasks");

        migrationBuilder.DropColumn(
            name: "column_id",
            schema: "internal",
            table: "tasks");

        migrationBuilder.DropColumn(
            name: "position",
            schema: "internal",
            table: "tasks");

        migrationBuilder.DropColumn(
            name: "project_id",
            schema: "internal",
            table: "tasks");
    }
}
