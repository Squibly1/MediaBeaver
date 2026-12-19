using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaBeaver.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class OverwriteFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "FileSystem_OverwriteFiles",
                table: "Settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true); // on by default, as for a new install
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FileSystem_OverwriteFiles",
                table: "Settings");
        }
    }
}
