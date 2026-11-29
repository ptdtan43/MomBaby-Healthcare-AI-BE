using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MomOi.API.Migrations
{
    /// <inheritdoc />
    public partial class AddUserAcquisition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "user_acquisition_changes",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<string>(type: "text", nullable: false),
                    changed_by_user_id = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    old_source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    old_medium = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    old_campaign = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    old_content = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    new_source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    new_medium = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    new_campaign = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    new_content = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_acquisition_changes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_acquisitions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<string>(type: "text", nullable: false),
                    source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    medium = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    campaign = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    content = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    first_seen_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    edited_by_admin = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_acquisitions", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_acquisitions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_user_acquisition_changes_user_id",
                table: "user_acquisition_changes",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_acquisitions_source_campaign",
                table: "user_acquisitions",
                columns: new[] { "source", "campaign" });

            migrationBuilder.CreateIndex(
                name: "ix_user_acquisitions_user_id",
                table: "user_acquisitions",
                column: "user_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "user_acquisition_changes");

            migrationBuilder.DropTable(
                name: "user_acquisitions");
        }
    }
}
