using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OBE.Migrations
{
    /// <inheritdoc />
    public partial class CoursesProgramFkNoAction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK__courses__program__4F7CD00D",
                table: "courses");

            migrationBuilder.AddForeignKey(
                name: "FK__courses__program__4F7CD00D",
                table: "courses",
                column: "program_id",
                principalTable: "programs",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK__courses__program__4F7CD00D",
                table: "courses");

            migrationBuilder.AddForeignKey(
                name: "FK__courses__program__4F7CD00D",
                table: "courses",
                column: "program_id",
                principalTable: "programs",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
