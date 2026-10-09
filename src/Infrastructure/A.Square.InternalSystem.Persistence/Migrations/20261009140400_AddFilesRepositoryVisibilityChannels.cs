using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddFilesRepositoryVisibilityChannels : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Every existing file/link was implicitly visible to the whole company; backfill them to General so
        // this migration cannot narrow access to content that used to be company-wide (D-049).
        migrationBuilder.AddColumn<string>(
            name: "visibility_channel",
            schema: "internal",
            table: "repository_files",
            type: "character varying(32)",
            maxLength: 32,
            nullable: false,
            defaultValue: "General");

        migrationBuilder.AddColumn<Guid>(
            name: "visibility_department_id",
            schema: "internal",
            table: "repository_files",
            type: "uuid",
            nullable: true);

        // Every existing external link pointed at a Drive-style external folder (the only kind the repository
        // supported before D-049); backfill legacy rows to Drive to preserve their meaning.
        migrationBuilder.AddColumn<string>(
            name: "kind",
            schema: "internal",
            table: "repository_external_links",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Drive");

        migrationBuilder.AddColumn<string>(
            name: "visibility_channel",
            schema: "internal",
            table: "repository_external_links",
            type: "character varying(32)",
            maxLength: 32,
            nullable: false,
            defaultValue: "General");

        migrationBuilder.AddColumn<Guid>(
            name: "visibility_department_id",
            schema: "internal",
            table: "repository_external_links",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_repository_files_visibility_channel_department_id",
            schema: "internal",
            table: "repository_files",
            columns: new[] { "visibility_channel", "visibility_department_id" });

        migrationBuilder.AddCheckConstraint(
            name: "ck_repository_files_visibility_department_pair",
            schema: "internal",
            table: "repository_files",
            sql: "(visibility_channel = 'Department' AND visibility_department_id IS NOT NULL)\nOR\n(visibility_channel <> 'Department' AND visibility_department_id IS NULL)");

        migrationBuilder.AddForeignKey(
            name: "fk_repository_files_visibility_department",
            schema: "internal",
            table: "repository_files",
            column: "visibility_department_id",
            principalSchema: "internal",
            principalTable: "departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.CreateIndex(
            name: "ix_repository_external_links_visibility_channel_department_id",
            schema: "internal",
            table: "repository_external_links",
            columns: new[] { "visibility_channel", "visibility_department_id" });

        migrationBuilder.AddCheckConstraint(
            name: "ck_repository_external_links_visibility_department_pair",
            schema: "internal",
            table: "repository_external_links",
            sql: "(visibility_channel = 'Department' AND visibility_department_id IS NOT NULL)\nOR\n(visibility_channel <> 'Department' AND visibility_department_id IS NULL)");

        migrationBuilder.AddForeignKey(
            name: "fk_repository_external_links_visibility_department",
            schema: "internal",
            table: "repository_external_links",
            column: "visibility_department_id",
            principalSchema: "internal",
            principalTable: "departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_repository_files_visibility_department",
            schema: "internal",
            table: "repository_files");

        migrationBuilder.DropIndex(
            name: "ix_repository_files_visibility_channel_department_id",
            schema: "internal",
            table: "repository_files");

        migrationBuilder.DropCheckConstraint(
            name: "ck_repository_files_visibility_department_pair",
            schema: "internal",
            table: "repository_files");

        migrationBuilder.DropForeignKey(
            name: "fk_repository_external_links_visibility_department",
            schema: "internal",
            table: "repository_external_links");

        migrationBuilder.DropIndex(
            name: "ix_repository_external_links_visibility_channel_department_id",
            schema: "internal",
            table: "repository_external_links");

        migrationBuilder.DropCheckConstraint(
            name: "ck_repository_external_links_visibility_department_pair",
            schema: "internal",
            table: "repository_external_links");

        migrationBuilder.DropColumn(
            name: "visibility_channel",
            schema: "internal",
            table: "repository_files");

        migrationBuilder.DropColumn(
            name: "visibility_department_id",
            schema: "internal",
            table: "repository_files");

        migrationBuilder.DropColumn(
            name: "kind",
            schema: "internal",
            table: "repository_external_links");

        migrationBuilder.DropColumn(
            name: "visibility_channel",
            schema: "internal",
            table: "repository_external_links");

        migrationBuilder.DropColumn(
            name: "visibility_department_id",
            schema: "internal",
            table: "repository_external_links");
    }
}
