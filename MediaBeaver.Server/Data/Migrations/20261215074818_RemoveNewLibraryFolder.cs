using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaBeaver.Server.Data.Migrations
{
    /// <summary>
    /// Removes the new library folder (it moves to the Organise page) and renames the library folder
    /// to the default library folder, keeping its saved value.
    /// </summary>
    public partial class RemoveNewLibraryFolder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Paths_NewLibraryFolder",
                table: "Settings");

            migrationBuilder.RenameColumn(
                name: "Paths_LibraryFolder",
                table: "Settings",
                newName: "Paths_DefaultLibraryFolder");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Paths_DefaultLibraryFolder",
                table: "Settings",
                newName: "Paths_LibraryFolder");

            migrationBuilder.AddColumn<string>(
                name: "Paths_NewLibraryFolder",
                table: "Settings",
                type: "TEXT",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");
        }
    }
}
