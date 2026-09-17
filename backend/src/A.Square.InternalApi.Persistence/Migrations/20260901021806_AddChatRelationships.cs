using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalApi.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChatRelationships : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddForeignKey(
                name: "FK_chat_attachments_chat_conversations_conversation_id",
                table: "chat_attachments",
                column: "conversation_id",
                principalTable: "chat_conversations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_chat_message_events_chat_conversations_conversation_id",
                table: "chat_message_events",
                column: "conversation_id",
                principalTable: "chat_conversations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_chat_attachments_chat_conversations_conversation_id",
                table: "chat_attachments");

            migrationBuilder.DropForeignKey(
                name: "FK_chat_message_events_chat_conversations_conversation_id",
                table: "chat_message_events");
        }
    }
}
