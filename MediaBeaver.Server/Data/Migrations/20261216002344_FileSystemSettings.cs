using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaBeaver.Server.Data.Migrations
{
    /// <summary>
    /// The Paths settings become File System settings: the structure is renamed (keeping its value),
    /// and the music file extensions and copy-or-move choice are added with their defaults.
    /// </summary>
    public partial class FileSystemSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Paths_DesiredStructure",
                table: "Settings",
                newName: "FileSystem_NewLibraryStructure");

            migrationBuilder.AddColumn<bool>(
                name: "FileSystem_CopyFiles",
                table: "Settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            // The saved settings row gets the same defaults as new settings. (Written out rather than
            // read from FileSystemSettings, so this migration stays the same if the defaults change later.)
            migrationBuilder.AddColumn<string>(
                name: "FileSystem_MusicFileExtensions",
                table: "Settings",
                type: "TEXT",
                maxLength: 500,
                nullable: false,
                defaultValue: ".mp3, .flac, .m4a, .aac, .ogg, .opus, .wma, .wav, .aif, .aiff, .ape, .wv");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FileSystem_CopyFiles",
                table: "Settings");

            migrationBuilder.DropColumn(
                name: "FileSystem_MusicFileExtensions",
                table: "Settings");

            migrationBuilder.RenameColumn(
                name: "FileSystem_NewLibraryStructure",
                table: "Settings",
                newName: "Paths_DesiredStructure");
        }
    }
}
