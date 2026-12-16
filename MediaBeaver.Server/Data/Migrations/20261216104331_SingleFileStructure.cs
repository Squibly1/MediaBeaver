using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaBeaver.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class SingleFileStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Back to one "File structure" setting, with new placeholder rules. The old default becomes the
            // new one. A changed pattern is converted: {Band} was the album artist or the artist, and an
            // empty "()" used to be dropped automatically, which [ ] now does.
            migrationBuilder.Sql(
                """
                UPDATE "Settings" SET "FileSystem_NewLibraryStructure" =
                    CASE "FileSystem_NewLibraryStructure"
                        WHEN '{Band}\{Album}({Year})\{TrackNumber}{Title}'
                            THEN '{AlbumArtist}|{Artist}\{Album}[ ({Year})]\[{DiscNumber}-]{TrackNumber} {Title}'
                        ELSE replace(replace("FileSystem_NewLibraryStructure",
                            '{Band}', '{AlbumArtist}|{Artist}'), '({Year})', '[({Year})]')
                    END;
                """);

            migrationBuilder.DropColumn(
                name: "FileSystem_MultiDiscLibraryStructure",
                table: "Settings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FileSystem_MultiDiscLibraryStructure",
                table: "Settings",
                type: "TEXT",
                maxLength: 500,
                nullable: false,
                defaultValue: @"{Band}\{Album}({Year})\{DiscNumber}-{TrackNumber}{Title}");

            migrationBuilder.Sql(
                """
                UPDATE "Settings" SET "FileSystem_NewLibraryStructure" =
                    replace("FileSystem_NewLibraryStructure", '{AlbumArtist}|{Artist}', '{Band}');
                """);
        }
    }
}
