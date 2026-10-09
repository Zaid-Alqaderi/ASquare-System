using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddCareerOpportunityRowVersion : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // A per-row random default (not a single static Guid.Empty) so every existing row gets a real,
        // distinct row version to start from.
        migrationBuilder.AddColumn<Guid>(
            name: "row_version",
            schema: "internal",
            table: "career_opportunities",
            type: "uuid",
            nullable: false,
            defaultValueSql: "gen_random_uuid()");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "row_version",
            schema: "internal",
            table: "career_opportunities");
    }
}
