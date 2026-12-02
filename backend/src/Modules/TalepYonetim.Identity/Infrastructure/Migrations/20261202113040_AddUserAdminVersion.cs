using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalepYonetim.Identity.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUserAdminVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "admin_version",
                schema: "identity",
                table: "user",
                type: "uuid",
                nullable: false,
                defaultValueSql: "gen_random_uuid()"); // existing users get a version of their own (A-7)
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "admin_version",
                schema: "identity",
                table: "user");
        }
    }
}
