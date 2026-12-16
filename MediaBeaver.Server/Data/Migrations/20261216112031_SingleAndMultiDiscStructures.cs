using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaBeaver.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class SingleAndMultiDiscStructures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FileSystem_MultiDiscLibraryStructure",
                table: "Settings",
                type: "TEXT",
                maxLength: 500,
                nullable: false,
                defaultValue: @"{Artist}\{Album} ({Year})\Disk {DiscNumber}\{TrackNumber} {Title}");

            // Back to the original placeholders from the one-field rules: the one-field default becomes the
            // new single-disc default, {AlbumArtist}|{Artist} becomes {Band} again, and [({Year})] goes back to
            // ({Year}), which is dropped automatically when there's no year.
            migrationBuilder.Sql(
                """
                UPDATE "Settings" SET "FileSystem_NewLibraryStructure" =
                    CASE "FileSystem_NewLibraryStructure"
                        WHEN '{AlbumArtist}|{Artist}\{Album}[ ({Year})]\[{DiscNumber}-]{TrackNumber} {Title}'
                            THEN '{Artist}\{Album} ({Year})\{TrackNumber} {Title}'
                        ELSE replace(replace("FileSystem_NewLibraryStructure",
                            '{AlbumArtist}|{Artist}', '{Band}'), '[({Year})]', '({Year})')
                    END;
                """);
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
