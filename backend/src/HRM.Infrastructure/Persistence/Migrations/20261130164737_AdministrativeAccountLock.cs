using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRM.Next.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdministrativeAccountLock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsAdministrativelyLocked",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Recover administrative locks recorded before there was a separate state column.
            migrationBuilder.Sql("""
                UPDATE account
                SET IsAdministrativelyLocked = 1
                FROM dbo.AspNetUsers account
                WHERE account.IsActive = 0 AND account.PasswordHash IS NOT NULL
                    AND EXISTS (
                        SELECT 1 FROM audit.AuditEvents entry
                        WHERE entry.Action = N'accounts.disabled' AND entry.EntityName = N'HrmUser'
                            AND TRY_CONVERT(uniqueidentifier, entry.EntityId) = account.Id
                    )
                    AND NOT EXISTS (
                        SELECT 1 FROM personnel.EmployeeProfiles employee
                        WHERE employee.UserId = account.Id AND employee.Status IN (N'DaNghiViec', N'DinhChi')
                    );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsAdministrativelyLocked",
                table: "AspNetUsers");
        }
    }
}
