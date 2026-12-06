using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRM.Next.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DesktopDepartmentKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DesktopId",
                schema: "personnel",
                table: "Departments",
                type: "int",
                nullable: true);

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'dbo.PhongBan', N'U') IS NOT NULL
                EXEC(N'
                    IF EXISTS (SELECT LTRIM(RTRIM(TenPhongBan)) FROM dbo.PhongBan
                               GROUP BY LTRIM(RTRIM(TenPhongBan)) HAVING COUNT(*) > 1)
                        THROW 51021, ''Tên phòng ban Windows phải duy nhất trước khi gắn mã.'', 1;
                    UPDATE target
                    SET DesktopId = source.MaPhongBan
                    FROM personnel.Departments target
                    JOIN dbo.PhongBan source ON target.Name = LTRIM(RTRIM(source.TenPhongBan));
                ');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Departments_DesktopId",
                schema: "personnel",
                table: "Departments",
                column: "DesktopId",
                unique: true,
                filter: "[DesktopId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Departments_DesktopId",
                schema: "personnel",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "DesktopId",
                schema: "personnel",
                table: "Departments");
        }
    }
}
