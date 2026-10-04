using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddProjectLinkToRepositoryFiles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "project_id",
            schema: "internal",
            table: "repository_files",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_repository_files_project_id",
            schema: "internal",
            table: "repository_files",
            column: "project_id");

        migrationBuilder.AddForeignKey(
            name: "fk_repository_files_project",
            schema: "internal",
            table: "repository_files",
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
            name: "fk_repository_files_project",
            schema: "internal",
            table: "repository_files");

        migrationBuilder.DropIndex(
            name: "ix_repository_files_project_id",
            schema: "internal",
            table: "repository_files");

        migrationBuilder.DropColumn(
            name: "project_id",
            schema: "internal",
            table: "repository_files");
    }
}
