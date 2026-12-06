using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Authora.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WebhookEventsFromAndConcurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EventsFrom",
                schema: "audit",
                table: "webhooks",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            // Existing webhooks receive the events from their creation on, as they did before.
            migrationBuilder.Sql("UPDATE audit.webhooks SET \"EventsFrom\" = \"CreatedAt\";");

            // The xmin system column is the concurrency token of webhooks; PostgreSQL has it on every row, nothing to add.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EventsFrom",
                schema: "audit",
                table: "webhooks");
        }
    }
}
