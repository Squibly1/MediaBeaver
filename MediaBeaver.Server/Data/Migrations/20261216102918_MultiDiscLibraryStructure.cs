using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaBeaver.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class MultiDiscLibraryStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing settings get the default multi-disc pattern, as new ones do.
            migrationBuilder.AddColumn<string>(
                name: "FileSystem_MultiDiscLibraryStructure",
                table: "Settings",
                type: "TEXT",
                maxLength: 500,
                nullable: false,
                defaultValue: @"{Band}\{Album}({Year})\{DiscNumber}-{TrackNumber}{Title}");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FileSystem_MultiDiscLibraryStructure",
                table: "Settings");
        }
    }
}
