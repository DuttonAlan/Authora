using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Authora.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSelfRegistration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "registration_emails",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    NormalizedEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    SentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_registration_emails", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "registration_policy",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    RequireApproval = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_registration_policy", x => x.Id);
                    table.CheckConstraint("ck_registration_policy_singleton", "\"Id\" = '00000000-0000-0000-0000-000000000002'");
                });

            migrationBuilder.CreateTable(
                name: "registration_requests",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    FirstName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    LastName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ReturnUrl = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_registration_requests", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_registration_emails_NormalizedEmail_SentAt",
                schema: "auth",
                table: "registration_emails",
                columns: new[] { "NormalizedEmail", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_registration_emails_SentAt",
                schema: "auth",
                table: "registration_emails",
                column: "SentAt");

            migrationBuilder.CreateIndex(
                name: "IX_registration_requests_ExpiresAt",
                schema: "auth",
                table: "registration_requests",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_registration_requests_NormalizedEmail",
                schema: "auth",
                table: "registration_requests",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "IX_registration_requests_TokenHash",
                schema: "auth",
                table: "registration_requests",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "registration_emails",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "registration_policy",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "registration_requests",
                schema: "auth");
        }
    }
}
