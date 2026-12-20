using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Querify.Integrations.Common.Persistence.IntegrationsDb.Migrations
{
    /// <inheritdoc />
    public partial class GmailPushRouting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PushMailboxKey",
                schema: "integrations",
                table: "Profiles",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PushSubscriptionKey",
                schema: "integrations",
                table: "Profiles",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PushTopicKey",
                schema: "integrations",
                table: "Profiles",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Profiles_PushMailboxKey",
                schema: "integrations",
                table: "Profiles",
                column: "PushMailboxKey",
                filter: "\"PushMailboxKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Profiles_PushSubscriptionKey",
                schema: "integrations",
                table: "Profiles",
                column: "PushSubscriptionKey",
                unique: true,
                filter: "\"PushSubscriptionKey\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Profiles_PushMailboxKey",
                schema: "integrations",
                table: "Profiles");

            migrationBuilder.DropIndex(
                name: "IX_Profiles_PushSubscriptionKey",
                schema: "integrations",
                table: "Profiles");

            migrationBuilder.DropColumn(
                name: "PushMailboxKey",
                schema: "integrations",
                table: "Profiles");

            migrationBuilder.DropColumn(
                name: "PushSubscriptionKey",
                schema: "integrations",
                table: "Profiles");

            migrationBuilder.DropColumn(
                name: "PushTopicKey",
                schema: "integrations",
                table: "Profiles");
        }
    }
}
