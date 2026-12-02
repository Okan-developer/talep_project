using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TalepYonetim.Catalog.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "catalog");

            migrationBuilder.CreateTable(
                name: "approval_workflow",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_approval_workflow", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "approval_step",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    workflow_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order = table.Column<int>(type: "integer", nullable: false),
                    approver_rule = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_approval_step", x => x.id);
                    table.ForeignKey(
                        name: "FK_approval_step_approval_workflow_workflow_id",
                        column: x => x.workflow_id,
                        principalSchema: "catalog",
                        principalTable: "approval_workflow",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "request_category",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    it_unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    workflow_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_request_category", x => x.id);
                    table.ForeignKey(
                        name: "FK_request_category_approval_workflow_workflow_id",
                        column: x => x.workflow_id,
                        principalSchema: "catalog",
                        principalTable: "approval_workflow",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "approval_workflow",
                columns: new[] { "id", "name" },
                values: new object[] { new Guid("019ad000-0000-7000-8000-000000000001"), "Doğrudan iletim" });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "request_category",
                columns: new[] { "id", "it_unit", "name", "sort_order", "workflow_id" },
                values: new object[,]
                {
                    { new Guid("019ad000-0000-7000-8000-000000000101"), "Software", "Hata Bildirimi", 1, new Guid("019ad000-0000-7000-8000-000000000001") },
                    { new Guid("019ad000-0000-7000-8000-000000000102"), "Software", "Yeni Geliştirme", 2, new Guid("019ad000-0000-7000-8000-000000000001") },
                    { new Guid("019ad000-0000-7000-8000-000000000103"), "Software", "Değişiklik Talebi", 3, new Guid("019ad000-0000-7000-8000-000000000001") },
                    { new Guid("019ad000-0000-7000-8000-000000000201"), "System", "Donanım", 1, new Guid("019ad000-0000-7000-8000-000000000001") },
                    { new Guid("019ad000-0000-7000-8000-000000000202"), "System", "Yetki/Erişim", 2, new Guid("019ad000-0000-7000-8000-000000000001") },
                    { new Guid("019ad000-0000-7000-8000-000000000203"), "System", "Sunucu", 3, new Guid("019ad000-0000-7000-8000-000000000001") },
                    { new Guid("019ad000-0000-7000-8000-000000000204"), "System", "Ağ", 4, new Guid("019ad000-0000-7000-8000-000000000001") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_approval_step_workflow_id_order",
                schema: "catalog",
                table: "approval_step",
                columns: new[] { "workflow_id", "order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_request_category_it_unit_name",
                schema: "catalog",
                table: "request_category",
                columns: new[] { "it_unit", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_request_category_workflow_id",
                schema: "catalog",
                table: "request_category",
                column: "workflow_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "approval_step",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "request_category",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "approval_workflow",
                schema: "catalog");
        }
    }
}
