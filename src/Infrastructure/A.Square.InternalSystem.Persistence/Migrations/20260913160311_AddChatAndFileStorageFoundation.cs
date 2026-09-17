using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

    /// <inheritdoc />
    public partial class AddChatAndFileStorageFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "chat_conversations",
                schema: "internal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    created_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    direct_first_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                    direct_second_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                    archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_chat_conversations", x => x.id);
                    table.CheckConstraint("ck_chat_conversations_shape", "\"conversation_type\" IN ('Direct', 'Group')\nAND (\n  (\n    \"conversation_type\" = 'Direct'\n    AND \"title\" IS NULL\n    AND \"direct_first_employee_id\" IS NOT NULL\n    AND \"direct_second_employee_id\" IS NOT NULL\n    AND \"direct_first_employee_id\" <> \"direct_second_employee_id\"\n    AND \"direct_first_employee_id\" < \"direct_second_employee_id\"\n  )\n  OR\n  (\n    \"conversation_type\" = 'Group'\n    AND \"title\" IS NOT NULL\n    AND btrim(\"title\") <> ''\n    AND \"direct_first_employee_id\" IS NULL\n    AND \"direct_second_employee_id\" IS NULL\n  )\n)");
                    table.ForeignKey(
                        name: "fk_chat_conversations_created_by_employee",
                        column: x => x.created_by_employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chat_conversations_direct_first_employee",
                        column: x => x.direct_first_employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chat_conversations_direct_second_employee",
                        column: x => x.direct_second_employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stored_file_objects",
                schema: "internal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    blob_container = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    blob_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    content_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    sha256_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    scan_status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    scanned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stored_file_objects", x => x.id);
                    table.CheckConstraint("ck_stored_file_objects_scan_status", "\"scan_status\" IN ('Pending', 'Clean', 'Infected', 'Failed')");
                    table.CheckConstraint("ck_stored_file_objects_size", "\"size_bytes\" > 0");
                });

            migrationBuilder.CreateTable(
                name: "chat_conversation_members",
                schema: "internal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_name_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    member_role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    added_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    joined_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    left_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    visible_from_sequence = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    last_read_sequence = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_chat_conversation_members", x => x.id);
                    table.CheckConstraint("ck_chat_conversation_members_shape", "\"visible_from_sequence\" >= 0 AND \"last_read_sequence\" >= 0 AND (\"left_at\" IS NULL OR \"left_at\" >= \"joined_at\")");
                    table.ForeignKey(
                        name: "fk_chat_conversation_members_added_by_employee",
                        column: x => x.added_by_employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chat_conversation_members_conversation",
                        column: x => x.conversation_id,
                        principalSchema: "internal",
                        principalTable: "chat_conversations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chat_conversation_members_employee",
                        column: x => x.employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "chat_messages",
                schema: "internal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<long>(type: "bigint", nullable: false),
                    sender_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("pk_chat_messages", x => x.id);
                    table.CheckConstraint("ck_chat_messages_body", "\"body\" IS NULL OR btrim(\"body\") <> ''");
                    table.CheckConstraint("ck_chat_messages_client_id", "\"client_message_id\" <> '00000000-0000-0000-0000-000000000000'");
                    table.ForeignKey(
                        name: "fk_chat_messages_conversation",
                        column: x => x.conversation_id,
                        principalSchema: "internal",
                        principalTable: "chat_conversations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chat_messages_sender_employee",
                        column: x => x.sender_employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "chat_attachments",
                schema: "internal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    message_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stored_file_object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    validated_content_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    scan_state = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_chat_attachments", x => x.id);
                    table.CheckConstraint("ck_chat_attachments_scan_state", "\"size_bytes\" > 0 AND \"scan_state\" IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed')");
                    table.ForeignKey(
                        name: "fk_chat_attachments_conversation",
                        column: x => x.conversation_id,
                        principalSchema: "internal",
                        principalTable: "chat_conversations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chat_attachments_message",
                        column: x => x.message_id,
                        principalSchema: "internal",
                        principalTable: "chat_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chat_attachments_stored_file_object",
                        column: x => x.stored_file_object_id,
                        principalSchema: "internal",
                        principalTable: "stored_file_objects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chat_attachments_uploaded_by_employee",
                        column: x => x.uploaded_by_employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "chat_message_events",
                schema: "internal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    message_id = table.Column<Guid>(type: "uuid", nullable: true),
                    event_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    sequence = table.Column<long>(type: "bigint", nullable: false),
                    actor_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_chat_message_events", x => x.id);
                    table.CheckConstraint("ck_chat_message_events_type", "\"event_type\" IN ('message.created', 'message.updated', 'message.deleted', 'read.updated', 'conversation.membershipChanged')");
                    table.ForeignKey(
                        name: "fk_chat_message_events_actor_employee",
                        column: x => x.actor_employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chat_message_events_conversation",
                        column: x => x.conversation_id,
                        principalSchema: "internal",
                        principalTable: "chat_conversations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chat_message_events_message",
                        column: x => x.message_id,
                        principalSchema: "internal",
                        principalTable: "chat_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_chat_attachments_conversation_message",
                schema: "internal",
                table: "chat_attachments",
                columns: new[] { "conversation_id", "message_id" });

            migrationBuilder.CreateIndex(
                name: "ix_chat_attachments_message_id",
                schema: "internal",
                table: "chat_attachments",
                column: "message_id");

            migrationBuilder.CreateIndex(
                name: "ix_chat_attachments_staged_owner",
                schema: "internal",
                table: "chat_attachments",
                columns: new[] { "conversation_id", "uploaded_by_employee_id", "message_id" });

            migrationBuilder.CreateIndex(
                name: "ix_chat_attachments_uploaded_by_employee_id",
                schema: "internal",
                table: "chat_attachments",
                column: "uploaded_by_employee_id");

            migrationBuilder.CreateIndex(
                name: "ux_chat_attachments_stored_file_object",
                schema: "internal",
                table: "chat_attachments",
                column: "stored_file_object_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_chat_conversation_members_added_by_employee_id",
                schema: "internal",
                table: "chat_conversation_members",
                column: "added_by_employee_id");

            migrationBuilder.CreateIndex(
                name: "ix_chat_conversation_members_employee_membership",
                schema: "internal",
                table: "chat_conversation_members",
                columns: new[] { "employee_id", "left_at" });

            migrationBuilder.CreateIndex(
                name: "ux_chat_conversation_members_active_employee",
                schema: "internal",
                table: "chat_conversation_members",
                columns: new[] { "conversation_id", "employee_id" },
                unique: true,
                filter: "\"left_at\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_chat_conversations_created_by_employee_id",
                schema: "internal",
                table: "chat_conversations",
                column: "created_by_employee_id");

            migrationBuilder.CreateIndex(
                name: "ix_chat_conversations_direct_second_employee_id",
                schema: "internal",
                table: "chat_conversations",
                column: "direct_second_employee_id");

            migrationBuilder.CreateIndex(
                name: "ux_chat_conversations_active_direct_pair",
                schema: "internal",
                table: "chat_conversations",
                columns: new[] { "direct_first_employee_id", "direct_second_employee_id" },
                unique: true,
                filter: "\"archived_at\" IS NULL AND \"conversation_type\" = 'Direct'");

            migrationBuilder.CreateIndex(
                name: "ix_chat_message_events_actor_employee_id",
                schema: "internal",
                table: "chat_message_events",
                column: "actor_employee_id");

            migrationBuilder.CreateIndex(
                name: "ix_chat_message_events_conversation_sequence",
                schema: "internal",
                table: "chat_message_events",
                columns: new[] { "conversation_id", "sequence" });

            migrationBuilder.CreateIndex(
                name: "ix_chat_message_events_message_id",
                schema: "internal",
                table: "chat_message_events",
                column: "message_id");

            migrationBuilder.CreateIndex(
                name: "ix_chat_messages_sender_employee_id",
                schema: "internal",
                table: "chat_messages",
                column: "sender_employee_id");

            migrationBuilder.CreateIndex(
                name: "ux_chat_messages_client_id",
                schema: "internal",
                table: "chat_messages",
                columns: new[] { "conversation_id", "sender_employee_id", "client_message_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_chat_messages_conversation_sequence",
                schema: "internal",
                table: "chat_messages",
                columns: new[] { "conversation_id", "sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stored_file_objects_sha256_hash",
                schema: "internal",
                table: "stored_file_objects",
                column: "sha256_hash");

            migrationBuilder.CreateIndex(
                name: "ux_stored_file_objects_container_key",
                schema: "internal",
                table: "stored_file_objects",
                columns: new[] { "blob_container", "blob_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "chat_attachments",
                schema: "internal");

            migrationBuilder.DropTable(
                name: "chat_conversation_members",
                schema: "internal");

            migrationBuilder.DropTable(
                name: "chat_message_events",
                schema: "internal");

            migrationBuilder.DropTable(
                name: "stored_file_objects",
                schema: "internal");

            migrationBuilder.DropTable(
                name: "chat_messages",
                schema: "internal");

            migrationBuilder.DropTable(
                name: "chat_conversations",
                schema: "internal");
        }
    }
