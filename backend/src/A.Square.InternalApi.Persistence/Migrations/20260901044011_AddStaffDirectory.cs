using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalApi.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffDirectory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "staff_directory_entries",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    business_role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    department_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    is_administration_committee_member = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_directory_entries", x => new { x.tenant_id, x.object_id });
                    table.CheckConstraint("ck_staff_directory_entries_business_role", "\"business_role\" IN ('Employee', 'Head', 'GlobalAdministrator', 'CEO')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_staff_directory_entries_active_name",
                table: "staff_directory_entries",
                columns: new[] { "is_active", "display_name" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "staff_directory_entries");
        }
    }
}
