using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalepYonetim.Identity.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUserIsActive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                schema: "identity",
                table: "user",
                type: "boolean",
                nullable: false,
                defaultValue: true); // existing users stay active (spec 0005, R-5)
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_active",
                schema: "identity",
                table: "user");
        }
    }
}
