using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OBE.Migrations
{
    /// <inheritdoc />
    public partial class AddInstructorPeriodHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_course_instructors_course_instructor",
                table: "course_instructors");

            migrationBuilder.AddColumn<int>(
                name: "course_section_id",
                table: "course_instructors",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_course_instructors_course_id",
                table: "course_instructors",
                column: "course_id");

            migrationBuilder.CreateIndex(
                name: "UX_course_instructors_open_section",
                table: "course_instructors",
                column: "course_section_id",
                unique: true,
                filter: "[ended_at] IS NULL AND [course_section_id] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_course_instructors_course_sections",
                table: "course_instructors",
                column: "course_section_id",
                principalTable: "course_sections",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_course_instructors_course_sections",
                table: "course_instructors");

            migrationBuilder.DropIndex(
                name: "IX_course_instructors_course_id",
                table: "course_instructors");

            migrationBuilder.DropIndex(
                name: "UX_course_instructors_open_section",
                table: "course_instructors");

            migrationBuilder.DropColumn(
                name: "course_section_id",
                table: "course_instructors");

            migrationBuilder.CreateIndex(
                name: "UX_course_instructors_course_instructor",
                table: "course_instructors",
                columns: new[] { "course_id", "instructor_id" },
                unique: true,
                filter: "[semester] IS NULL");
        }
    }
}
