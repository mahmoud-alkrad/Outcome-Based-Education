using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OBE.Migrations
{
    /// <inheritdoc />
    public partial class AddProgramCoordinators : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "program_coordinators",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    program_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    created_by_user_id = table.Column<int>(type: "int", nullable: false),
                    ended_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ended_by_user_id = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_program_coordinators", x => x.id);
                    table.CheckConstraint("CK_program_coordinators_end", "([ended_at] IS NULL AND [ended_by_user_id] IS NULL) OR ([ended_at] IS NOT NULL AND [ended_by_user_id] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_program_coordinators_created_by_users",
                        column: x => x.created_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_program_coordinators_ended_by_users",
                        column: x => x.ended_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_program_coordinators_programs",
                        column: x => x.program_id,
                        principalTable: "programs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_program_coordinators_users",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_program_coordinators_created_by_user_id",
                table: "program_coordinators",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_program_coordinators_ended_by_user_id",
                table: "program_coordinators",
                column: "ended_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_program_coordinators_program_id",
                table: "program_coordinators",
                column: "program_id");

            migrationBuilder.CreateIndex(
                name: "IX_program_coordinators_user_id",
                table: "program_coordinators",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "UX_program_coordinators_open",
                table: "program_coordinators",
                columns: new[] { "user_id", "program_id" },
                unique: true,
                filter: "[ended_at] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The table is history (D2, D10): once it has a row, dropping it needs its own explicit approval, not a rollback.
            // Check and drop are one batch. A generated script puts GO between operations, and a tool that continues after an
            // error (e.g. SSMS) would otherwise still run a separate DROP TABLE.
            migrationBuilder.Sql(
                "IF EXISTS (SELECT 1 FROM [program_coordinators] WITH (TABLOCKX, HOLDLOCK)) " +
                "BEGIN; THROW 51000, 'program_coordinators has assignment history. Dropping it needs explicit approval.', 1; END; " +
                "DROP TABLE [program_coordinators];");
        }
    }
}
