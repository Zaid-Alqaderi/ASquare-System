using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;
/// <inheritdoc />
public partial class AddChatEmojiReactions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_chat_message_reactions_reaction",
            schema: "internal",
            table: "chat_message_reactions");

        migrationBuilder.AddCheckConstraint(
            name: "ck_chat_message_reactions_reaction",
            schema: "internal",
            table: "chat_message_reactions",
            sql: "char_length(btrim(\"reaction\")) > 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_chat_message_reactions_reaction",
            schema: "internal",
            table: "chat_message_reactions");

        migrationBuilder.AddCheckConstraint(
            name: "ck_chat_message_reactions_reaction",
            schema: "internal",
            table: "chat_message_reactions",
            sql: "\"reaction\" IN ('like', 'love', 'haha', 'wow', 'sad', 'angry')");
    }
}
