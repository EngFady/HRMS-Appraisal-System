using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace emp_demo5.Migrations
{
    /// <inheritdoc />
    public partial class SalaryAdjRecommander : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SalaryAdjustementRecommendByHrCode",
                table: "Evaluations",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SalaryAdjustementRecommendByName",
                table: "Evaluations",
                type: "NVARCHAR2(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SalaryAdjustementRecommendedDate",
                table: "Evaluations",
                type: "TIMESTAMP(7)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SalaryAdjustementRecommendByHrCode",
                table: "Evaluations");

            migrationBuilder.DropColumn(
                name: "SalaryAdjustementRecommendByName",
                table: "Evaluations");

            migrationBuilder.DropColumn(
                name: "SalaryAdjustementRecommendedDate",
                table: "Evaluations");
        }
    }
}
