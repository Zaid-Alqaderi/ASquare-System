using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class BackfillEmployeeGenderDefaultMale : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Pre-existing employees were hired before gender became a required field; default them to
        // 'Male' so the frontend's strict Gender parser does not fail closed on legacy rows. New hires
        // always pass an explicit gender through the Employment Portal hire wizard going forward.
        migrationBuilder.Sql(
            """
            UPDATE internal.employees
            SET gender = 'Male'
            WHERE gender IS NULL;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Data backfill is not reversible to its prior (unknown) state.
    }
}
