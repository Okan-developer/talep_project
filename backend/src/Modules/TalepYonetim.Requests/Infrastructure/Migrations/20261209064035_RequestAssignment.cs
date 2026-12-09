using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalepYonetim.Requests.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RequestAssignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "assignee_name",
                schema: "requests",
                table: "request_history",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "previous_assignee_name",
                schema: "requests",
                table: "request_history",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "assignee_id",
                schema: "requests",
                table: "request",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_request_assignee_id",
                schema: "requests",
                table: "request",
                column: "assignee_id");

            migrationBuilder.CreateIndex(
                name: "IX_request_it_unit_created_at",
                schema: "requests",
                table: "request",
                columns: new[] { "it_unit", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_request_assignee_id",
                schema: "requests",
                table: "request");

            migrationBuilder.DropIndex(
                name: "IX_request_it_unit_created_at",
                schema: "requests",
                table: "request");

            migrationBuilder.DropColumn(
                name: "assignee_name",
                schema: "requests",
                table: "request_history");

            migrationBuilder.DropColumn(
                name: "previous_assignee_name",
                schema: "requests",
                table: "request_history");

            migrationBuilder.DropColumn(
                name: "assignee_id",
                schema: "requests",
                table: "request");
        }
    }
}
