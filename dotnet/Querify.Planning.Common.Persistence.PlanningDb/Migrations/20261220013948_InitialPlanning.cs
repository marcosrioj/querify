using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Querify.Planning.Common.Persistence.PlanningDb.Migrations
{
    /// <inheritdoc />
    public partial class InitialPlanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "planning");

            migrationBuilder.CreateTable(
                name: "__ChangeHistory",
                schema: "planning",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    KeyId = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    TableName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ChangedFrom = table.Column<string>(type: "text", nullable: true),
                    ChangedTo = table.Column<string>(type: "text", nullable: true),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK___ChangeHistory", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Activities",
                schema: "planning",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    RecordId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    Source = table.Column<string>(type: "text", nullable: false),
                    Action = table.Column<string>(type: "text", nullable: false),
                    Details = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Activities", x => x.Id);
                    table.UniqueConstraint("AK_Activities_TenantId_UserId_Id", x => new { x.TenantId, x.UserId, x.Id });
                    table.ForeignKey(
                        name: "FK_Activities_Activities_TenantId_UserId_ParentId",
                        columns: x => new { x.TenantId, x.UserId, x.ParentId },
                        principalSchema: "planning",
                        principalTable: "Activities",
                        principalColumns: new[] { "TenantId", "UserId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Lists",
                schema: "planning",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lists", x => x.Id);
                    table.UniqueConstraint("AK_Lists_TenantId_UserId_Id", x => new { x.TenantId, x.UserId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "Records",
                schema: "planning",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    Title = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    Description = table.Column<string>(type: "character varying(8192)", maxLength: 8192, nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    ExternalId = table.Column<string>(type: "text", nullable: true),
                    SeriesId = table.Column<Guid>(type: "uuid", nullable: true),
                    ScheduleJson = table.Column<string>(type: "text", nullable: true),
                    OccurrenceDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Recurrence = table.Column<string>(type: "text", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CompletedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ListId = table.Column<Guid>(type: "uuid", nullable: true),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Deadline = table.Column<DateOnly>(type: "date", nullable: true),
                    AgendaDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    StartUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EndUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Zone = table.Column<string>(type: "text", nullable: false),
                    Location = table.Column<string>(type: "text", nullable: false),
                    Visibility = table.Column<string>(type: "text", nullable: false),
                    Transparency = table.Column<string>(type: "text", nullable: false),
                    ColorId = table.Column<string>(type: "text", nullable: true),
                    ReminderMode = table.Column<string>(type: "text", nullable: false),
                    RemindersJson = table.Column<string>(type: "text", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Records", x => x.Id);
                    table.UniqueConstraint("AK_Records_TenantId_UserId_Id", x => new { x.TenantId, x.UserId, x.Id });
                    table.ForeignKey(
                        name: "FK_Records_Lists_TenantId_UserId_ListId",
                        columns: x => new { x.TenantId, x.UserId, x.ListId },
                        principalSchema: "planning",
                        principalTable: "Lists",
                        principalColumns: new[] { "TenantId", "UserId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Records_Records_TenantId_UserId_ParentId",
                        columns: x => new { x.TenantId, x.UserId, x.ParentId },
                        principalSchema: "planning",
                        principalTable: "Records",
                        principalColumns: new[] { "TenantId", "UserId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Activities_TenantId_UserId_CreatedDate",
                schema: "planning",
                table: "Activities",
                columns: new[] { "TenantId", "UserId", "CreatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Activities_TenantId_UserId_ParentId",
                schema: "planning",
                table: "Activities",
                columns: new[] { "TenantId", "UserId", "ParentId" });

            migrationBuilder.CreateIndex(
                name: "IX_Activities_TenantId_UserId_RecordId_CreatedDate",
                schema: "planning",
                table: "Activities",
                columns: new[] { "TenantId", "UserId", "RecordId", "CreatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Activities_TenantId_UserId_Source_Action_Status",
                schema: "planning",
                table: "Activities",
                columns: new[] { "TenantId", "UserId", "Source", "Action", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PlanningActivity_TenantId",
                schema: "planning",
                table: "Activities",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Lists_TenantId_UserId_Title",
                schema: "planning",
                table: "Lists",
                columns: new[] { "TenantId", "UserId", "Title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaskList_TenantId",
                schema: "planning",
                table: "Lists",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanningRecord_TenantId",
                schema: "planning",
                table: "Records",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Records_TenantId_UserId_ExternalId",
                schema: "planning",
                table: "Records",
                columns: new[] { "TenantId", "UserId", "ExternalId" },
                unique: true,
                filter: "\"ExternalId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Records_TenantId_UserId_Kind_AgendaDate",
                schema: "planning",
                table: "Records",
                columns: new[] { "TenantId", "UserId", "Kind", "AgendaDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Records_TenantId_UserId_Kind_Deadline",
                schema: "planning",
                table: "Records",
                columns: new[] { "TenantId", "UserId", "Kind", "Deadline" });

            migrationBuilder.CreateIndex(
                name: "IX_Records_TenantId_UserId_Kind_OccurrenceDate",
                schema: "planning",
                table: "Records",
                columns: new[] { "TenantId", "UserId", "Kind", "OccurrenceDate" },
                filter: "\"ScheduleJson\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Records_TenantId_UserId_Kind_StartUtc",
                schema: "planning",
                table: "Records",
                columns: new[] { "TenantId", "UserId", "Kind", "StartUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Records_TenantId_UserId_Kind_UpdatedDate",
                schema: "planning",
                table: "Records",
                columns: new[] { "TenantId", "UserId", "Kind", "UpdatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Records_TenantId_UserId_ListId",
                schema: "planning",
                table: "Records",
                columns: new[] { "TenantId", "UserId", "ListId" });

            migrationBuilder.CreateIndex(
                name: "IX_Records_TenantId_UserId_ParentId",
                schema: "planning",
                table: "Records",
                columns: new[] { "TenantId", "UserId", "ParentId" });

            migrationBuilder.CreateIndex(
                name: "IX_Records_TenantId_UserId_SeriesId_DueDate",
                schema: "planning",
                table: "Records",
                columns: new[] { "TenantId", "UserId", "SeriesId", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "UX_Planning_Occurrence",
                schema: "planning",
                table: "Records",
                columns: new[] { "TenantId", "UserId", "SeriesId", "OccurrenceDate" },
                unique: true,
                filter: "\"SeriesId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "__ChangeHistory",
                schema: "planning");

            migrationBuilder.DropTable(
                name: "Activities",
                schema: "planning");

            migrationBuilder.DropTable(
                name: "Records",
                schema: "planning");

            migrationBuilder.DropTable(
                name: "Lists",
                schema: "planning");
        }
    }
}
