using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Authora.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class JwtAccessTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AuthenticatedAt",
                schema: "auth",
                table: "grants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AccessTokenFormat",
                schema: "identity",
                table: "clients",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MaxAccessTokenLifetime",
                schema: "identity",
                table: "clients",
                type: "integer",
                nullable: false,
                defaultValue: 900);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AuthenticatedAt",
                schema: "auth",
                table: "grants");

            migrationBuilder.DropColumn(
                name: "AccessTokenFormat",
                schema: "identity",
                table: "clients");

            migrationBuilder.DropColumn(
                name: "MaxAccessTokenLifetime",
                schema: "identity",
                table: "clients");
        }
    }
}
