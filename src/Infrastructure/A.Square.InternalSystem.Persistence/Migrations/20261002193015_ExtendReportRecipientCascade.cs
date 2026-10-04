using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class ExtendReportRecipientCascade : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_report_recipients_kind",
            schema: "internal",
            table: "report_recipients");

        migrationBuilder.AddCheckConstraint(
            name: "ck_report_recipients_kind",
            schema: "internal",
            table: "report_recipients",
            sql: "recipient_kind IN ('DepartmentHead', 'Administration', 'CEO', 'Employee')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_report_recipients_kind",
            schema: "internal",
            table: "report_recipients");

        migrationBuilder.AddCheckConstraint(
            name: "ck_report_recipients_kind",
            schema: "internal",
            table: "report_recipients",
            sql: "recipient_kind IN ('DepartmentHead', 'Administration', 'CEO')");
    }
}
