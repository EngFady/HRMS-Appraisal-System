using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace emp_demo5.Migrations
{
    /// <inheritdoc />
    public partial class EvaMgtSrvPr1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PromotionRecommendedByHrCode",
                table: "Evaluations",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromotionRecommendedByName",
                table: "Evaluations",
                type: "NVARCHAR2(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PromotionRecommendedDate",
                table: "Evaluations",
                type: "TIMESTAMP(7)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PromotionRecommendedByHrCode",
                table: "Evaluations");

            migrationBuilder.DropColumn(
                name: "PromotionRecommendedByName",
                table: "Evaluations");

            migrationBuilder.DropColumn(
                name: "PromotionRecommendedDate",
                table: "Evaluations");
        }
    }
}
