using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalepYonetim.Identity.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUserMustChangePassword : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "must_change_password",
                schema: "identity",
                table: "user",
                type: "boolean",
                nullable: false,
                defaultValue: false); // existing users are not asked to change their password (spec 0006, R-6)
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "must_change_password",
                schema: "identity",
                table: "user");
        }
    }
}
