using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddCareers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "career_opportunities",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                description = table.Column<string>(type: "text", nullable: false),
                engagement_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                deadline = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                display_order = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_career_opportunities", x => x.id);
                table.CheckConstraint("ck_career_opportunities_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_career_opportunities_engagement_type", "engagement_type IN ('internship', 'full-time', 'part-time', 'contract')");
                table.CheckConstraint("ck_career_opportunities_slug_kebab", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
                table.CheckConstraint("ck_career_opportunities_status", "status IN ('Draft', 'Open', 'Closed', 'Archived')");
                table.ForeignKey(
                    name: "fk_career_opportunities_departments_department_id",
                    column: x => x.department_id,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "opportunity_skills",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                opportunity_id = table.Column<Guid>(type: "uuid", nullable: false),
                skill_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_opportunity_skills", x => x.id);
                table.CheckConstraint("ck_opportunity_skills_display_order_nonnegative", "display_order >= 0");
                table.ForeignKey(
                    name: "fk_opportunity_skills_career_opportunities_opportunity_id",
                    column: x => x.opportunity_id,
                    principalSchema: "internal",
                    principalTable: "career_opportunities",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_career_opportunities_department_id",
            schema: "internal",
            table: "career_opportunities",
            column: "department_id");

        migrationBuilder.CreateIndex(
            name: "ix_career_opportunities_slug",
            schema: "internal",
            table: "career_opportunities",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_career_opportunities_status_published_at_deadline",
            schema: "internal",
            table: "career_opportunities",
            columns: new[] { "status", "published_at", "deadline" });

        migrationBuilder.CreateIndex(
            name: "ix_opportunity_skills_opportunity_id_display_order",
            schema: "internal",
            table: "opportunity_skills",
            columns: new[] { "opportunity_id", "display_order" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "opportunity_skills",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "career_opportunities",
            schema: "internal");
    }
}
