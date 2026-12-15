using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediaBeaver.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    ProtectedApiKey = table.Column<string>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                    Connection_Effort = table.Column<string>(type: "TEXT", nullable: false),
                    Connection_MaxRetries = table.Column<int>(type: "INTEGER", nullable: false),
                    Connection_Model = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Paths_DesiredStructure = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Paths_LibraryFolder = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Paths_NewLibraryFolder = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Prompt_GroupFilesByFolder = table.Column<bool>(type: "INTEGER", nullable: false),
                    Prompt_SystemPrompt = table.Column<string>(type: "TEXT", maxLength: 20000, nullable: false),
                    Prompt_UserPrompt = table.Column<string>(type: "TEXT", maxLength: 20000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Settings", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Settings");
        }
    }
}
