using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaBeaver.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class OnlyShowMusicFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The saved settings row gets the same default as new settings (on).
            migrationBuilder.AddColumn<bool>(
                name: "FileSystem_OnlyShowMusicFiles",
                table: "Settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FileSystem_OnlyShowMusicFiles",
                table: "Settings");
        }
    }
}
