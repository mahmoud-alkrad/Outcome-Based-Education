using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OBE.Migrations
{
    /// <inheritdoc />
    public partial class AddUniquePloCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_program_goals_program_id_code",
                table: "program_goals",
                columns: new[] { "program_id", "code" },
                unique: true,
                filter: "[program_id] IS NOT NULL AND [code] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_program_goals_program_id_code",
                table: "program_goals");
        }
    }
}
