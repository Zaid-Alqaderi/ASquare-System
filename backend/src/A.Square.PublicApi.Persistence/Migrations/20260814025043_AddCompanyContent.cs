using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.PublicApi.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "company_profile",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    tagline = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    definition = table.Column<string>(type: "text", nullable: false),
                    story = table.Column<string>(type: "text", nullable: false),
                    mission = table.Column<string>(type: "text", nullable: true),
                    vision = table.Column<string>(type: "text", nullable: true),
                    values_json = table.Column<string>(type: "jsonb", nullable: true),
                    is_published = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_company_profile", x => x.id);
                    table.CheckConstraint("ck_company_profile_values_json_array", "values_json IS NULL OR jsonb_typeof(values_json) = 'array'");
                });

            migrationBuilder.CreateTable(
                name: "contact_channels",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    value = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    is_published = table.Column<bool>(type: "boolean", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contact_channels", x => x.id);
                    table.CheckConstraint("ck_contact_channels_channel_type", "channel_type IN ('email', 'phone', 'social', 'address')");
                    table.CheckConstraint("ck_contact_channels_display_order_nonnegative", "display_order >= 0");
                    table.ForeignKey(
                        name: "FK_contact_channels_company_profile_company_profile_id",
                        column: x => x.company_profile_id,
                        principalTable: "company_profile",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "company_profile",
                columns: new[] { "id", "created_at", "definition", "is_published", "mission", "name", "story", "tagline", "updated_at", "values_json", "vision" },
                values: new object[] { new Guid("22222222-2222-2222-2222-222222222201"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "A Square is a student-driven startup founded at Jordan University of Science and Technology (JUST), bringing together students from technology, business, engineering, design, architecture, and media to build real-world client solutions.", true, "To create a collaborative ecosystem where students, graduates, and industry professionals work together to transform ideas into impactful projects. Through innovation, technology, mentorship, and hands-on experience, A Square equips the next generation with the knowledge, confidence, and opportunities needed to thrive in the real world.", "A Square", "A Square was created to provide students and recent graduates with an environment where they can apply their knowledge, collaborate across different disciplines, and gain practical experience by working on real projects that create measurable value.\n\nAt its core, A Square brings together students from diverse fields—including technology, business, engineering, design, architecture, and media—to work as one team. Through collaboration, mentorship, and innovation, members develop practical solutions for businesses and startups while continuously learning from real challenges.", "Bridging the Gap Between Academic Learning & Real-World Impact", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "[{\"title\":\"Collaboration\",\"description\":\"We believe the best ideas are built together through teamwork and shared knowledge.\"},{\"title\":\"Innovation\",\"description\":\"We embrace creativity and emerging technologies to solve real-world challenges.\"},{\"title\":\"Growth\",\"description\":\"We are committed to continuous learning, personal development, and professional excellence.\"},{\"title\":\"Impact\",\"description\":\"Every project we build is designed to create measurable value for clients, students, and society.\"},{\"title\":\"Community\",\"description\":\"We invest in people by creating opportunities and dedicating ten percent of our net profits to supporting financially struggling students.\"},{\"title\":\"Integrity\",\"description\":\"We work with honesty, responsibility, and accountability in every project and partnership.\"}]", "To bridge the gap between academic education and the professional world by empowering students to gain real-world experience, develop practical skills, and build successful careers while creating meaningful solutions for businesses and communities." });

            migrationBuilder.CreateIndex(
                name: "ux_company_profile_single_published",
                table: "company_profile",
                column: "is_published",
                unique: true,
                filter: "is_published = true");

            migrationBuilder.CreateIndex(
                name: "ix_contact_channels_profile_public_order",
                table: "contact_channels",
                columns: new[] { "company_profile_id", "is_published", "display_order" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "contact_channels");

            migrationBuilder.DropTable(
                name: "company_profile");
        }
    }
}
