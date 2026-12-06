using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRM.Next.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowZeroMonthlyBase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Salary_Positive",
                schema: "payroll",
                table: "SalaryHistory");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Salary_NonNegative",
                schema: "payroll",
                table: "SalaryHistory",
                sql: "[MonthlyBase]>=0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Salary_NonNegative",
                schema: "payroll",
                table: "SalaryHistory");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Salary_Positive",
                schema: "payroll",
                table: "SalaryHistory",
                sql: "[MonthlyBase]>0");
        }
    }
}
