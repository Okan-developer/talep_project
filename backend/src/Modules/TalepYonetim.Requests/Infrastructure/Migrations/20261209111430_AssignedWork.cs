using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalepYonetim.Requests.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AssignedWork : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_request_assignee_id",
                schema: "requests",
                table: "request");

            migrationBuilder.CreateIndex(
                name: "IX_request_assignee_id_created_at",
                schema: "requests",
                table: "request",
                columns: new[] { "assignee_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_request_assignee_id_created_at",
                schema: "requests",
                table: "request");

            migrationBuilder.CreateIndex(
                name: "IX_request_assignee_id",
                schema: "requests",
                table: "request",
                column: "assignee_id");
        }
    }
}
