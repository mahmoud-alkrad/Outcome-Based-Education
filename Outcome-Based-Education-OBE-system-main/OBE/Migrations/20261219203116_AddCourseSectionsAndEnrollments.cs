using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OBE.Migrations
{
    /// <inheritdoc />
    public partial class AddCourseSectionsAndEnrollments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No default value for the two NOT NULL changes: an assignment without a course or an instructor must stop
            // the migration instead of silently becoming id 0.
            migrationBuilder.DropForeignKey(
                name: "FK__course_in__cours__628FA481",
                table: "course_instructors");

            migrationBuilder.DropIndex(
                name: "IX_course_instructors_course_id",
                table: "course_instructors");

            migrationBuilder.AlterColumn<int>(
                name: "instructor_id",
                table: "course_instructors",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "course_id",
                table: "course_instructors",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ended_at",
                table: "course_instructors",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_course_instructors_id_course_id",
                table: "course_instructors",
                columns: new[] { "id", "course_id" });

            migrationBuilder.CreateTable(
                name: "course_sections",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    course_id = table.Column<int>(type: "int", nullable: false),
                    academic_year = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    semester = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    section_number = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    course_instructor_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_course_sections", x => x.id);
                    table.UniqueConstraint("AK_course_sections_id_course_term", x => new { x.id, x.course_id, x.academic_year, x.semester });
                    table.CheckConstraint("CK_course_sections_academic_year", "[academic_year] LIKE '[0-9][0-9][0-9][0-9]/[0-9][0-9][0-9][0-9]'");
                    table.CheckConstraint("CK_course_sections_section_number", "LEN([section_number]) > 0");
                    table.CheckConstraint("CK_course_sections_semester", "[semester] IN ('First', 'Second', 'Summer')");
                    table.ForeignKey(
                        name: "FK_course_sections_course_instructors",
                        columns: x => new { x.course_instructor_id, x.course_id },
                        principalTable: "course_instructors",
                        principalColumns: new[] { "id", "course_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_course_sections_courses",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "course_enrollments",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_id = table.Column<int>(type: "int", nullable: false),
                    course_section_id = table.Column<int>(type: "int", nullable: false),
                    course_id = table.Column<int>(type: "int", nullable: false),
                    academic_year = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    semester = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    out_of_program = table.Column<bool>(type: "bit", nullable: false),
                    override_by_user_id = table.Column<int>(type: "int", nullable: true),
                    override_reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_course_enrollments", x => x.id);
                    table.CheckConstraint("CK_course_enrollments_override", "([out_of_program] = 0 AND [override_by_user_id] IS NULL AND [override_reason] IS NULL) OR ([out_of_program] = 1 AND [override_by_user_id] IS NOT NULL AND LEN([override_reason]) > 0)");
                    table.CheckConstraint("CK_course_enrollments_status", "[status] IN ('Active', 'Withdrawn', 'Completed')");
                    table.ForeignKey(
                        name: "FK_course_enrollments_course_sections",
                        columns: x => new { x.course_section_id, x.course_id, x.academic_year, x.semester },
                        principalTable: "course_sections",
                        principalColumns: new[] { "id", "course_id", "academic_year", "semester" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_course_enrollments_override_users",
                        column: x => x.override_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_course_enrollments_students",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "UX_course_instructors_course_instructor",
                table: "course_instructors",
                columns: new[] { "course_id", "instructor_id" },
                unique: true,
                filter: "[semester] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_course_enrollments_course_section_id_course_id_academic_year_semester",
                table: "course_enrollments",
                columns: new[] { "course_section_id", "course_id", "academic_year", "semester" });

            migrationBuilder.CreateIndex(
                name: "IX_course_enrollments_override_by_user_id",
                table: "course_enrollments",
                column: "override_by_user_id");

            migrationBuilder.CreateIndex(
                name: "UX_course_enrollments_student_course_term",
                table: "course_enrollments",
                columns: new[] { "student_id", "course_id", "academic_year", "semester" },
                unique: true,
                filter: "[status] <> 'Withdrawn'");

            migrationBuilder.CreateIndex(
                name: "UX_course_enrollments_student_section",
                table: "course_enrollments",
                columns: new[] { "student_id", "course_section_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_course_sections_course_instructor_id_course_id",
                table: "course_sections",
                columns: new[] { "course_instructor_id", "course_id" });

            migrationBuilder.CreateIndex(
                name: "UX_course_sections_course_term_number",
                table: "course_sections",
                columns: new[] { "course_id", "academic_year", "semester", "section_number" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK__course_in__cours__628FA481",
                table: "course_instructors",
                column: "course_id",
                principalTable: "courses",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK__course_in__cours__628FA481",
                table: "course_instructors");

            migrationBuilder.DropTable(
                name: "course_enrollments");

            migrationBuilder.DropTable(
                name: "course_sections");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_course_instructors_id_course_id",
                table: "course_instructors");

            migrationBuilder.DropIndex(
                name: "UX_course_instructors_course_instructor",
                table: "course_instructors");

            migrationBuilder.DropColumn(
                name: "ended_at",
                table: "course_instructors");

            migrationBuilder.AlterColumn<int>(
                name: "instructor_id",
                table: "course_instructors",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "course_id",
                table: "course_instructors",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.CreateIndex(
                name: "IX_course_instructors_course_id",
                table: "course_instructors",
                column: "course_id");

            migrationBuilder.AddForeignKey(
                name: "FK__course_in__cours__628FA481",
                table: "course_instructors",
                column: "course_id",
                principalTable: "courses",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
