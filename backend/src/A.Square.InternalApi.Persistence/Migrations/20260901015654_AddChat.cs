using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalApi.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "chat_conversations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by_object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_object_id = table.Column<Guid>(type: "uuid", nullable: true),
                    direct_first_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    direct_first_object_id = table.Column<Guid>(type: "uuid", nullable: true),
                    direct_second_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    direct_second_object_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_conversations", x => x.id);
                    table.CheckConstraint("ck_chat_conversations_shape", "\"conversation_type\" IN ('Direct', 'Group')\nAND (\n  (\n    \"conversation_type\" = 'Direct'\n    AND \"title\" IS NULL\n    AND \"owner_tenant_id\" IS NULL\n    AND \"owner_object_id\" IS NULL\n    AND \"direct_first_tenant_id\" IS NOT NULL\n    AND \"direct_first_object_id\" IS NOT NULL\n    AND \"direct_second_tenant_id\" IS NOT NULL\n    AND \"direct_second_object_id\" IS NOT NULL\n    AND (\n      \"direct_first_object_id\" < \"direct_second_object_id\"\n      OR (\n        \"direct_first_object_id\" = \"direct_second_object_id\"\n        AND \"direct_first_tenant_id\" < \"direct_second_tenant_id\"\n      )\n    )\n  )\n  OR\n  (\n    \"conversation_type\" = 'Group'\n    AND \"title\" IS NOT NULL\n    AND btrim(\"title\") <> ''\n    AND \"owner_tenant_id\" IS NOT NULL\n    AND \"owner_object_id\" IS NOT NULL\n    AND \"direct_first_tenant_id\" IS NULL\n    AND \"direct_first_object_id\" IS NULL\n    AND \"direct_second_tenant_id\" IS NULL\n    AND \"direct_second_object_id\" IS NULL\n  )\n)");
                });

            migrationBuilder.CreateTable(
                name: "chat_message_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    message_id = table.Column<Guid>(type: "uuid", nullable: true),
                    event_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    sequence = table.Column<long>(type: "bigint", nullable: false),
                    actor_tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_message_events", x => x.id);
                    table.CheckConstraint("ck_chat_message_events_type", "\"event_type\" IN ('message.created', 'message.updated', 'message.deleted', 'read.updated', 'conversation.membershipChanged')");
                });

            migrationBuilder.CreateTable(
                name: "chat_conversation_members",
                columns: table => new
                {
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_name_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    membership_role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    joined_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    left_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    last_read_sequence = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_conversation_members", x => new { x.conversation_id, x.tenant_id, x.object_id });
                    table.CheckConstraint("ck_chat_conversation_members_role", "\"membership_role\" IN ('Owner', 'Admin', 'Member')");
                    table.ForeignKey(
                        name: "FK_chat_conversation_members_chat_conversations_conversation_id",
                        column: x => x.conversation_id,
                        principalTable: "chat_conversations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "chat_messages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<long>(type: "bigint", nullable: false),
                    sender_tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sender_object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sender_display_name_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    client_message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    edited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_messages", x => x.id);
                    table.CheckConstraint("ck_chat_messages_body", "\"body\" IS NULL OR btrim(\"body\") <> ''");
                    table.CheckConstraint("ck_chat_messages_client_id", "\"client_message_id\" <> '00000000-0000-0000-0000-000000000000'");
                    table.ForeignKey(
                        name: "FK_chat_messages_chat_conversations_conversation_id",
                        column: x => x.conversation_id,
                        principalTable: "chat_conversations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "chat_attachments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stored_file_object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_name_snapshot = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    validated_content_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    scan_state = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_attachments", x => x.id);
                    table.CheckConstraint("ck_chat_attachments_scan_state", "\"scan_state\" IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed') AND \"size_bytes\" > 0");
                    table.ForeignKey(
                        name: "FK_chat_attachments_chat_messages_message_id",
                        column: x => x.message_id,
                        principalTable: "chat_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_chat_attachments_conversation_message",
                table: "chat_attachments",
                columns: new[] { "conversation_id", "message_id" });

            migrationBuilder.CreateIndex(
                name: "IX_chat_attachments_message_id",
                table: "chat_attachments",
                column: "message_id");

            migrationBuilder.CreateIndex(
                name: "ux_chat_attachments_stored_file_object",
                table: "chat_attachments",
                column: "stored_file_object_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_chat_conversation_members_actor_active",
                table: "chat_conversation_members",
                columns: new[] { "tenant_id", "object_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ux_chat_conversations_active_direct_pair",
                table: "chat_conversations",
                columns: new[] { "direct_first_tenant_id", "direct_first_object_id", "direct_second_tenant_id", "direct_second_object_id" },
                unique: true,
                filter: "\"is_active\" = TRUE AND \"conversation_type\" = 'Direct'");

            migrationBuilder.CreateIndex(
                name: "ix_chat_message_events_conversation_sequence",
                table: "chat_message_events",
                columns: new[] { "conversation_id", "sequence" });

            migrationBuilder.CreateIndex(
                name: "ux_chat_messages_client_id",
                table: "chat_messages",
                columns: new[] { "conversation_id", "sender_tenant_id", "sender_object_id", "client_message_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_chat_messages_conversation_sequence",
                table: "chat_messages",
                columns: new[] { "conversation_id", "sequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "chat_attachments");

            migrationBuilder.DropTable(
                name: "chat_conversation_members");

            migrationBuilder.DropTable(
                name: "chat_message_events");

            migrationBuilder.DropTable(
                name: "chat_messages");

            migrationBuilder.DropTable(
                name: "chat_conversations");
        }
    }
}
