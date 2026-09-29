using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddCommitteePermissions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "description",
            schema: "internal",
            table: "organizational_groups",
            type: "character varying(2000)",
            maxLength: 2000,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "is_system",
            schema: "internal",
            table: "organizational_groups",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "permissions",
            schema: "internal",
            columns: table => new
            {
                code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                module = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_permissions", x => x.code);
                table.CheckConstraint("ck_permissions_code_not_blank", "btrim(code) <> ''");
            });

        migrationBuilder.CreateTable(
            name: "organizational_group_membership_permission_grants",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organizational_group_membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                permission_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                granted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                granted_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                revoked_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_organizational_group_membership_permission_grants", x => x.id);
                table.CheckConstraint("ck_organizational_group_membership_permission_grants_revocation", "(revoked_at IS NULL AND revoked_by_employee_id IS NULL) OR (revoked_at IS NOT NULL AND revoked_by_employee_id IS NOT NULL AND revoked_at >= granted_at)");
                table.ForeignKey(
                    name: "fk_organizational_group_membership_permission_grants_granted_by_employee",
                    column: x => x.granted_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_organizational_group_membership_permission_grants_membership",
                    column: x => x.organizational_group_membership_id,
                    principalSchema: "internal",
                    principalTable: "organizational_group_memberships",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_organizational_group_membership_permission_grants_permission",
                    column: x => x.permission_code,
                    principalSchema: "internal",
                    principalTable: "permissions",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_organizational_group_membership_permission_grants_revoked_by_employee",
                    column: x => x.revoked_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "organizational_group_permission_grants",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organizational_group_id = table.Column<Guid>(type: "uuid", nullable: false),
                permission_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                granted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                granted_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                revoked_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_organizational_group_permission_grants", x => x.id);
                table.CheckConstraint("ck_organizational_group_permission_grants_revocation", "(revoked_at IS NULL AND revoked_by_employee_id IS NULL) OR (revoked_at IS NOT NULL AND revoked_by_employee_id IS NOT NULL AND revoked_at >= granted_at)");
                table.ForeignKey(
                    name: "fk_organizational_group_permission_grants_granted_by_employee",
                    column: x => x.granted_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_organizational_group_permission_grants_group",
                    column: x => x.organizational_group_id,
                    principalSchema: "internal",
                    principalTable: "organizational_groups",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_organizational_group_permission_grants_permission",
                    column: x => x.permission_code,
                    principalSchema: "internal",
                    principalTable: "permissions",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_organizational_group_permission_grants_revoked_by_employee",
                    column: x => x.revoked_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.UpdateData(
            schema: "internal",
            table: "organizational_groups",
            keyColumn: "id",
            keyValue: new Guid("30000000-0000-0000-0000-000000000001"),
            columns: new[] { "description", "is_system" },
            values: new object[] { null, true });

        migrationBuilder.InsertData(
            schema: "internal",
            table: "permissions",
            columns: new[] { "code", "description", "display_name", "module" },
            values: new object[,]
            {
                { "Calendar.ClientMeetings.View", "View client meetings and their meeting details.", "View client meetings", "Calendar" },
                { "Calendar.Projects.Manage", "View, create and manage Project calendar entries of either scope.", "Manage calendar projects", "Calendar" },
                { "Cms.Edit", "Read and edit draft website CMS content.", "Edit CMS", "Cms" },
                { "Cms.Publish", "Read website CMS drafts and publish them.", "Publish CMS", "Cms" },
                { "Credentials.Administer", "Suspend or restore credentials of employees who are not CEO or Administration.", "Administer credentials", "Credentials" },
                { "Employees.View", "Read-only access to the Employment Portal list and detail.", "View employees", "Employees" },
                { "Files.ManageAll", "Manage and see archived repository files of any owner.", "Manage all files", "Files" },
                { "Profiles.EditAny", "Edit any employee's permitted profile fields.", "Edit any profile", "Profiles" },
                { "Projects.ManageAll", "View and manage every project.", "Manage all projects", "Projects" },
                { "Projects.ViewAll", "View every project.", "View all projects", "Projects" },
                { "Services.ManageAll", "Manage the service catalog of any department.", "Manage all services", "Services" },
                { "Tasks.AssignAny", "Assign tasks to any active employee.", "Assign any employee", "Tasks" },
                { "Tasks.ViewAll", "View every task in the company.", "View all tasks", "Tasks" },
                { "Vendors.Edit", "View, open, create, update and archive vendors.", "Edit vendors", "Vendors" },
                { "Vendors.Open", "List vendors and open vendor details.", "Open vendors", "Vendors" },
                { "Vendors.View", "List vendors in the vendor directory.", "View vendors", "Vendors" }
            });

        migrationBuilder.CreateIndex(
            name: "ix_organizational_group_membership_permission_grants_granted_by_employee_id",
            schema: "internal",
            table: "organizational_group_membership_permission_grants",
            column: "granted_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_organizational_group_membership_permission_grants_permission_code",
            schema: "internal",
            table: "organizational_group_membership_permission_grants",
            column: "permission_code");

        migrationBuilder.CreateIndex(
            name: "ix_organizational_group_membership_permission_grants_revoked_by_employee_id",
            schema: "internal",
            table: "organizational_group_membership_permission_grants",
            column: "revoked_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_organizational_group_membership_permission_grants_active",
            schema: "internal",
            table: "organizational_group_membership_permission_grants",
            columns: new[] { "organizational_group_membership_id", "permission_code" },
            unique: true,
            filter: "revoked_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_organizational_group_permission_grants_granted_by_employee_id",
            schema: "internal",
            table: "organizational_group_permission_grants",
            column: "granted_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_organizational_group_permission_grants_permission_code",
            schema: "internal",
            table: "organizational_group_permission_grants",
            column: "permission_code");

        migrationBuilder.CreateIndex(
            name: "ix_organizational_group_permission_grants_revoked_by_employee_id",
            schema: "internal",
            table: "organizational_group_permission_grants",
            column: "revoked_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_organizational_group_permission_grants_active",
            schema: "internal",
            table: "organizational_group_permission_grants",
            columns: new[] { "organizational_group_id", "permission_code" },
            unique: true,
            filter: "revoked_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "organizational_group_membership_permission_grants",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "organizational_group_permission_grants",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "permissions",
            schema: "internal");

        migrationBuilder.DropColumn(
            name: "description",
            schema: "internal",
            table: "organizational_groups");

        migrationBuilder.DropColumn(
            name: "is_system",
            schema: "internal",
            table: "organizational_groups");
    }
}
