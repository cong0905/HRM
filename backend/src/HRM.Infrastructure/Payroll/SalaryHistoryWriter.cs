using System.Globalization;
using HRM.Next.Application.Common;
using HRM.Next.Application.Payroll;
using HRM.Next.Domain.Payroll;
using HRM.Next.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HRM.Next.Infrastructure.Payroll;

public sealed class SalaryHistoryWriter(HrmDbContext db)
{
    // The caller owns the transaction and the payroll source and employee locks.
    public async Task<SalaryHistoryEntry> SaveAsync(Guid employeeId, DateOnly effectiveFrom, decimal monthlyBase,
        string reason, Guid actorId, DateTimeOffset now, bool allowSameDayCorrection, CancellationToken token)
    {
        var closed = await db.PayrollPeriods.AsNoTracking().Where(p => p.Status == "Published" || p.Status == "Locked")
            .Select(p => p.PeriodCode).ToListAsync(token);
        if (closed.Any(code => PeriodMonth(code, out var month) && month.AddMonths(1).AddDays(-1) >= effectiveFrom))
            throw new ResourceConflictException("payroll.salary_closed_period", "Effective date changes a closed period.");

        var previous = await db.SalaryHistoryEntries.AsTracking().Where(s => s.EmployeeId == employeeId)
            .OrderByDescending(s => s.EffectiveFrom).FirstOrDefaultAsync(token);
        if (allowSameDayCorrection && previous?.EffectiveFrom == effectiveFrom)
        {
            previous.MonthlyBase = monthlyBase;
            previous.Reason = reason;
            return previous;
        }
        if (previous is not null)
        {
            if (effectiveFrom <= previous.EffectiveFrom)
                throw new ResourceConflictException("payroll.salary_effective_order", "Append dates must increase; overlapping/duplicate history is forbidden.");
            if (!previous.EffectiveTo.HasValue || previous.EffectiveTo >= effectiveFrom)
                previous.EffectiveTo = effectiveFrom.AddDays(-1);
            await db.SaveChangesAsync(token);
        }

        var row = new SalaryHistoryEntry
        {
            Id = Guid.NewGuid(), EmployeeId = employeeId, EffectiveFrom = effectiveFrom, MonthlyBase = monthlyBase,
            Reason = reason, CreatedAtUtc = now, CreatedBy = actorId
        };
        db.SalaryHistoryEntries.Add(row);
        return row;
    }

    private static bool PeriodMonth(string code, out DateOnly month) =>
        DateOnly.TryParseExact((code.Length >= 7 ? code[..7] : code) + "-01", "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out month);
}
