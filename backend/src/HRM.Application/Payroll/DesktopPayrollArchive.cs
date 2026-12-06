using HRM.Next.Application.Common;

namespace HRM.Next.Application.Payroll;

public sealed record DesktopPayrollRow(
    int Id, string EmployeeCode, string EmployeeName, int Month, int Year,
    decimal BaseSalary, int WorkDays, decimal OvertimeHours, decimal OvertimePay,
    decimal Allowances, decimal Bonus, decimal Penalty, decimal SocialInsurance, decimal HealthInsurance,
    decimal UnemploymentInsurance, decimal IncomeTax, decimal? Gross, decimal? Deductions, decimal? Net,
    DateTime CalculatedAt, string Status);

public interface IDesktopPayrollArchive
{
    Task<PagedResult<DesktopPayrollRow>> ListAsync(
        int? year, int? month, string? search, PageRequest page, CancellationToken token);
    Task<PayrollCsvFile> ExportAsync(int? year, int? month, string? search, CancellationToken token);
}
