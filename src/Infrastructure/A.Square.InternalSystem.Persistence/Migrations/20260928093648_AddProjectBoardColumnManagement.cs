using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddProjectBoardColumnManagement : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_project_board_columns_board_sort_order",
            schema: "internal",
            table: "project_board_columns");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "removed_at",
            schema: "internal",
            table: "project_board_columns",
            type: "timestamp with time zone",
            nullable: true);

        // A per-row random default (not a single static Guid.Empty) so every existing column gets a real,
        // non-empty row version - ProjectBoardColumn's constructor rejects Guid.Empty as an invariant.
        migrationBuilder.AddColumn<Guid>(
            name: "row_version",
            schema: "internal",
            table: "project_board_columns",
            type: "uuid",
            nullable: false,
            defaultValueSql: "gen_random_uuid()");

        migrationBuilder.CreateIndex(
            name: "ix_project_board_columns_active_sort_order",
            schema: "internal",
            table: "project_board_columns",
            columns: new[] { "board_id", "sort_order" },
            filter: "removed_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_project_board_columns_active_sort_order",
            schema: "internal",
            table: "project_board_columns");

        migrationBuilder.DropColumn(
            name: "removed_at",
            schema: "internal",
            table: "project_board_columns");

        migrationBuilder.DropColumn(
            name: "row_version",
            schema: "internal",
            table: "project_board_columns");

        migrationBuilder.CreateIndex(
            name: "ix_project_board_columns_board_sort_order",
            schema: "internal",
            table: "project_board_columns",
            columns: new[] { "board_id", "sort_order" });
    }
}
