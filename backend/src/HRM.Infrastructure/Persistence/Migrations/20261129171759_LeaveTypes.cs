using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRM.Next.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LeaveTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LeaveTypeCode",
                schema: "personnel",
                table: "LeaveRecords",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Annual");

            migrationBuilder.AddCheckConstraint(
                name: "CK_LeaveRecords_Type",
                schema: "personnel",
                table: "LeaveRecords",
                sql: "[LeaveTypeCode] IN ('Annual','Sick','Unpaid','Personal','Maternity')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_LeaveRecords_Type",
                schema: "personnel",
                table: "LeaveRecords");

            migrationBuilder.DropColumn(
                name: "LeaveTypeCode",
                schema: "personnel",
                table: "LeaveRecords");
        }
    }
}
