using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Authora.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SenderConstrainedTokensWithDpop : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "JwkThumbprint",
                schema: "auth",
                table: "refresh_tokens",
                type: "character varying(43)",
                maxLength: 43,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresDpop",
                schema: "identity",
                table: "clients",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DpopJkt",
                schema: "auth",
                table: "authorization_codes",
                type: "character varying(43)",
                maxLength: 43,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "JwkThumbprint",
                schema: "auth",
                table: "access_tokens",
                type: "character varying(43)",
                maxLength: 43,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "dpop_proofs",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProofHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dpop_proofs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_dpop_proofs_ExpiresAt",
                schema: "auth",
                table: "dpop_proofs",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_dpop_proofs_ProofHash",
                schema: "auth",
                table: "dpop_proofs",
                column: "ProofHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dpop_proofs",
                schema: "auth");

            migrationBuilder.DropColumn(
                name: "JwkThumbprint",
                schema: "auth",
                table: "refresh_tokens");

            migrationBuilder.DropColumn(
                name: "RequiresDpop",
                schema: "identity",
                table: "clients");

            migrationBuilder.DropColumn(
                name: "DpopJkt",
                schema: "auth",
                table: "authorization_codes");

            migrationBuilder.DropColumn(
                name: "JwkThumbprint",
                schema: "auth",
                table: "access_tokens");
        }
    }
}
