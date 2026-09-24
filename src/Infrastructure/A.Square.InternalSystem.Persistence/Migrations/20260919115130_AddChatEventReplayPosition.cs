using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddChatEventReplayPosition : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "position",
            schema: "internal",
            table: "chat_message_events",
            type: "bigint",
            nullable: false,
            defaultValue: 0L)
            .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);

        migrationBuilder.AddColumn<long>(
            name: "visible_from_event_position",
            schema: "internal",
            table: "chat_conversation_members",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.CreateIndex(
            name: "ux_chat_message_events_conversation_position",
            schema: "internal",
            table: "chat_message_events",
            columns: new[] { "conversation_id", "position" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_chat_message_events_conversation_position",
            schema: "internal",
            table: "chat_message_events");

        migrationBuilder.DropColumn(
            name: "position",
            schema: "internal",
            table: "chat_message_events");

        migrationBuilder.DropColumn(
            name: "visible_from_event_position",
            schema: "internal",
            table: "chat_conversation_members");
    }
}
