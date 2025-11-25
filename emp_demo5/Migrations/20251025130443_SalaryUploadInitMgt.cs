using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace emp_demo5.Migrations
{
    /// <inheritdoc />
    public partial class SalaryUploadInitMgt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SalaryUploads",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    HrCode = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Salary = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    UploadDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalaryUploads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalaryUploads_Employees_HrCode",
                        column: x => x.HrCode,
                        principalTable: "Employees",
                        principalColumn: "HrCode",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SalaryUploads_HrCode",
                table: "SalaryUploads",
                column: "HrCode");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SalaryUploads");
        }
    }
}
