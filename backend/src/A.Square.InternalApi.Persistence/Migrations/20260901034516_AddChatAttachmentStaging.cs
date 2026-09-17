using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalApi.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChatAttachmentStaging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "message_id",
                table: "chat_attachments",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "uploaded_by_object_id",
                table: "chat_attachments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "uploaded_by_tenant_id",
                table: "chat_attachments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "ix_chat_attachments_staged_owner",
                table: "chat_attachments",
                columns: new[] { "conversation_id", "uploaded_by_tenant_id", "uploaded_by_object_id", "message_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_chat_attachments_staged_owner",
                table: "chat_attachments");

            migrationBuilder.DropColumn(
                name: "uploaded_by_object_id",
                table: "chat_attachments");

            migrationBuilder.DropColumn(
                name: "uploaded_by_tenant_id",
                table: "chat_attachments");

            migrationBuilder.AlterColumn<Guid>(
                name: "message_id",
                table: "chat_attachments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
