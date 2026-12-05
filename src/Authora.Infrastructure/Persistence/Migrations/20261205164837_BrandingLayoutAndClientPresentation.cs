using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Authora.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BrandingLayoutAndClientPresentation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClientUri",
                schema: "identity",
                table: "clients",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PolicyUri",
                schema: "identity",
                table: "clients",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TosUri",
                schema: "identity",
                table: "clients",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "Background",
                schema: "identity",
                table: "branding",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BackgroundContentType",
                schema: "identity",
                table: "branding",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Layout",
                schema: "identity",
                table: "branding",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PrivacyUrl",
                schema: "identity",
                table: "branding",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupportUrl",
                schema: "identity",
                table: "branding",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TermsUrl",
                schema: "identity",
                table: "branding",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "client_logos",
                schema: "identity",
                columns: table => new
                {
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Image = table.Column<byte[]>(type: "bytea", nullable: false),
                    ContentType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Version = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_client_logos", x => x.ClientId);
                    table.ForeignKey(
                        name: "FK_client_logos_clients_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "identity",
                        principalTable: "clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "client_logos",
                schema: "identity");

            migrationBuilder.DropColumn(
                name: "ClientUri",
                schema: "identity",
                table: "clients");

            migrationBuilder.DropColumn(
                name: "PolicyUri",
                schema: "identity",
                table: "clients");

            migrationBuilder.DropColumn(
                name: "TosUri",
                schema: "identity",
                table: "clients");

            migrationBuilder.DropColumn(
                name: "Background",
                schema: "identity",
                table: "branding");

            migrationBuilder.DropColumn(
                name: "BackgroundContentType",
                schema: "identity",
                table: "branding");

            migrationBuilder.DropColumn(
                name: "Layout",
                schema: "identity",
                table: "branding");

            migrationBuilder.DropColumn(
                name: "PrivacyUrl",
                schema: "identity",
                table: "branding");

            migrationBuilder.DropColumn(
                name: "SupportUrl",
                schema: "identity",
                table: "branding");

            migrationBuilder.DropColumn(
                name: "TermsUrl",
                schema: "identity",
                table: "branding");
        }
    }
}
