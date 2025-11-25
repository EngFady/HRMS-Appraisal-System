using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace emp_demo5.Migrations
{
    /// <inheritdoc />
    public partial class SalaryUpSecondMgt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Allowance",
                table: "SalaryUploads",
                type: "decimal(18,2)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Allowance",
                table: "SalaryUploads");
        }
    }
}
