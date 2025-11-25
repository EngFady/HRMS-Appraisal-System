using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace emp_demo5.Migrations
{
    /// <inheritdoc />
    public partial class EmpComanyNameThirtyNineMgt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CompanyName",
                table: "Employees",
                type: "NUMBER(10)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompanyName",
                table: "Employees");
        }
    }
}
