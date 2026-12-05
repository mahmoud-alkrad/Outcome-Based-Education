using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OBE.Migrations
{
    // OBE-19: courses.mark from decimal(18, 0) to decimal(18, 2) so fractional marks are stored.
    // Up keeps every existing integer value (87 -> 87.00) as long as ABS(mark) < 10^16 (16 integer digits remain).
    // Down is lossy: any fraction saved after Up is rounded away.
    /// <inheritdoc />
    public partial class Obe19MarkPrecision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "mark",
                table: "courses",
                type: "decimal(18, 2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18, 0)",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "mark",
                table: "courses",
                type: "decimal(18, 0)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18, 2)",
                oldNullable: true);
        }
    }
}
