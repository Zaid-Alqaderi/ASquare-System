using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.PublicApi.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCareerOpportunityAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "career_opportunities",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateTable(
                name: "career_opportunity_audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    career_opportunity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_subject = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    actor_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    action = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    snapshot_payload = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    correlation_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_career_opportunity_audit", x => x.id);
                    table.CheckConstraint("ck_career_opportunity_audit_action", "action IN ('Create', 'Update', 'Open', 'Close', 'Archive')");
                    table.ForeignKey(
                        name: "FK_career_opportunity_audit_career_opportunities_career_opport~",
                        column: x => x.career_opportunity_id,
                        principalTable: "career_opportunities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_career_opportunity_audit_career_opportunity_id",
                table: "career_opportunity_audit",
                column: "career_opportunity_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "career_opportunity_audit");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "career_opportunities");
        }
    }
}
