using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddProjects : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "projects",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                start_date = table.Column<DateOnly>(type: "date", nullable: true),
                end_date = table.Column<DateOnly>(type: "date", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_projects", x => x.id);
                table.CheckConstraint("ck_projects_date_range", "start_date IS NULL OR end_date IS NULL OR end_date >= start_date");
                table.CheckConstraint("ck_projects_description_nonempty_when_present", "description IS NULL OR length(btrim(description)) > 0");
                table.CheckConstraint("ck_projects_name_nonempty", "length(btrim(name)) > 0");
                table.CheckConstraint("ck_projects_status", "status IN ('Planning', 'Active', 'OnHold', 'Completed', 'Cancelled')");
                table.ForeignKey(
                    name: "fk_projects_owner",
                    column: x => x.owner_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "project_boards",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_project_boards", x => x.id);
                table.ForeignKey(
                    name: "fk_project_boards_project",
                    column: x => x.project_id,
                    principalSchema: "internal",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "project_docs",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                content_md = table.Column<string>(type: "text", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_project_docs", x => x.id);
                table.CheckConstraint("ck_project_docs_title_nonempty", "length(btrim(title)) > 0");
                table.ForeignKey(
                    name: "fk_project_docs_created_by",
                    column: x => x.created_by,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_project_docs_project",
                    column: x => x.project_id,
                    principalSchema: "internal",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "project_members",
            schema: "internal",
            columns: table => new
            {
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_project_members", x => new { x.project_id, x.employee_id });
                table.CheckConstraint("ck_project_members_role", "role IN ('Manager', 'Member', 'Viewer')");
                table.ForeignKey(
                    name: "fk_project_members_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_project_members_project",
                    column: x => x.project_id,
                    principalSchema: "internal",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "project_board_columns",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                board_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_project_board_columns", x => x.id);
                table.CheckConstraint("ck_project_board_columns_name_nonempty", "length(btrim(name)) > 0");
                table.CheckConstraint("ck_project_board_columns_sort_order", "sort_order >= 0");
                table.ForeignKey(
                    name: "fk_project_board_columns_board",
                    column: x => x.board_id,
                    principalSchema: "internal",
                    principalTable: "project_boards",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_project_board_columns_board_sort_order",
            schema: "internal",
            table: "project_board_columns",
            columns: new[] { "board_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "ux_project_boards_project_id",
            schema: "internal",
            table: "project_boards",
            column: "project_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_project_docs_created_by",
            schema: "internal",
            table: "project_docs",
            column: "created_by");

        migrationBuilder.CreateIndex(
            name: "ix_project_docs_project_updated_at",
            schema: "internal",
            table: "project_docs",
            columns: new[] { "project_id", "updated_at" });

        migrationBuilder.CreateIndex(
            name: "ix_project_members_employee_id",
            schema: "internal",
            table: "project_members",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_projects_owner_status",
            schema: "internal",
            table: "projects",
            columns: new[] { "owner_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_projects_status",
            schema: "internal",
            table: "projects",
            column: "status");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "project_board_columns",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "project_docs",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "project_members",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "project_boards",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "projects",
            schema: "internal");
    }
}
