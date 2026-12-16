using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaBeaver.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class ClearMetadataTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "FileSystem_ClearMetadataTags",
                table: "Settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FileSystem_ClearMetadataTags",
                table: "Settings");
        }
    }
}
