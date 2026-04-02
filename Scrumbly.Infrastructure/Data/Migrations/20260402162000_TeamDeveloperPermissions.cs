using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scrumbly.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class TeamDeveloperPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SelfAssignStories",
                table: "team_settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "DevCanEditTitle",
                table: "team_settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DevCanEditDescription",
                table: "team_settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DevCanEditStatus",
                table: "team_settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SelfAssignStories",
                table: "team_settings");

            migrationBuilder.DropColumn(
                name: "DevCanEditTitle",
                table: "team_settings");

            migrationBuilder.DropColumn(
                name: "DevCanEditDescription",
                table: "team_settings");

            migrationBuilder.DropColumn(
                name: "DevCanEditStatus",
                table: "team_settings");
        }
    }
}
