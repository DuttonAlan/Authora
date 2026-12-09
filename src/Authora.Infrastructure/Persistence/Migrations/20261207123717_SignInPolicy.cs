using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Authora.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SignInPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CanSignIn",
                schema: "identity",
                table: "passkeys",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                schema: "auth",
                table: "passkey_challenges",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.CreateTable(
                name: "email_sign_in_codes",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CodeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    SecurityStamp = table.Column<Guid>(type: "uuid", nullable: true),
                    NormalizedEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    IsAfterPassword = table.Column<bool>(type: "boolean", nullable: false),
                    IsKnownBrowser = table.Column<bool>(type: "boolean", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ConsumedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_email_sign_in_codes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_email_sign_in_codes_users_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sign_in_policy",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PasswordEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    EmailCodeEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    PasskeyEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    RequireMfa = table.Column<bool>(type: "boolean", nullable: false),
                    EmailCodeAfterPassword = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sign_in_policy", x => x.Id);
                    table.CheckConstraint("ck_sign_in_policy_singleton", "\"Id\" = '00000000-0000-0000-0000-000000000001'");
                });

            migrationBuilder.CreateIndex(
                name: "IX_email_sign_in_codes_ExpiresAt",
                schema: "auth",
                table: "email_sign_in_codes",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_email_sign_in_codes_TokenHash",
                schema: "auth",
                table: "email_sign_in_codes",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_email_sign_in_codes_UserId_CreatedAt",
                schema: "auth",
                table: "email_sign_in_codes",
                columns: new[] { "UserId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "email_sign_in_codes",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "sign_in_policy",
                schema: "identity");

            migrationBuilder.DropColumn(
                name: "CanSignIn",
                schema: "identity",
                table: "passkeys");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                schema: "auth",
                table: "passkey_challenges",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
