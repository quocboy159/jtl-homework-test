using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkItemTracker.WorkItems.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialWorkItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "work_items");

            migrationBuilder.CreateTable(
                name: "work_items",
                schema: "work_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    assignee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_items", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_items_assignee_id_created_at_utc_id",
                schema: "work_items",
                table: "work_items",
                columns: new[] { "assignee_id", "created_at_utc", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "work_items",
                schema: "work_items");
        }
    }
}
