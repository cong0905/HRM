using System.Security.Claims;
using HRM.Next.Application.Authorization;
using HRM.Next.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRM.Next.Api.Controllers;

public sealed record HeadcountPoint(string Label, int Count);
public sealed record WorkforceOverview(int Employees, int Present, int OnLeave, int Late, decimal EmployeeGrowthPercent, decimal PresentPercent, int LeaveChange, int LateChange,
    IReadOnlyList<HeadcountPoint> Departments, IReadOnlyList<HeadcountPoint> Months);

[ApiController, Route("api/v1/dashboard/workforce"), Authorize]
public sealed class WorkforceDashboardController(HrmDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<WorkforceOverview>> Get(CancellationToken token)
    {
        var isAdmin = User.IsInRole(HrmRoles.SystemAdmin);
        if (!isAdmin && !User.HasClaim("permission", HrmPermissions.EmployeesRead)) return Forbid();

        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var assigned = db.HrEmployeeAssignments.Where(a => a.HrUserId == userId).Select(a => a.EmployeeId);
        var employees = db.EmployeeProfiles.Where(e => isAdmin || assigned.Contains(e.Id));
        var visibleIds = employees.Select(e => e.Id);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
        var yesterday = today.AddDays(-1);
        var lateAfter = new DateTimeOffset(today.ToDateTime(new TimeOnly(8, 30)), TimeSpan.FromHours(7));
        var yesterdayLateAfter = lateAfter.AddDays(-1);

        var employeeSnapshots = await employees.AsNoTracking()
            .Select(e => new { e.Id, e.DepartmentId, e.Status, e.HireDate, e.TerminationDate })
            .ToListAsync(token);
        var departmentNames = await db.Departments.AsNoTracking()
            .Select(d => new { d.Id, d.Name })
            .ToDictionaryAsync(d => d.Id, d => d.Name, token);

        var leaveWindows = await db.LeaveRecords.AsNoTracking()
            .Where(l => visibleIds.Contains(l.EmployeeId) && l.Status == "Approved" && l.StartDate <= today && l.EndDate >= yesterday)
            .Select(l => new { l.StartDate, l.EndDate })
            .ToListAsync(token);
        var onLeave = leaveWindows.Count(l => l.StartDate <= today && l.EndDate >= today);
        var previousLeave = leaveWindows.Count(l => l.StartDate <= yesterday && l.EndDate >= yesterday);

        var recentAttendance = await db.AttendanceSummaries.AsNoTracking()
            .Where(a => visibleIds.Contains(a.EmployeeId) && (a.BusinessDate == today || a.BusinessDate == yesterday))
            .Select(a => new { a.EmployeeId, a.BusinessDate, a.CheckInUtc })
            .ToListAsync(token);
        var late = recentAttendance.Count(a => a.BusinessDate == today && a.CheckInUtc > lateAfter);
        var previousLate = recentAttendance.Count(a => a.BusinessDate == yesterday && a.CheckInUtc > yesterdayLateAfter);
        var present = recentAttendance.Where(a => a.BusinessDate == today).Select(a => a.EmployeeId).Distinct().Count();

        var active = employeeSnapshots.Where(e => e.Status == "DangLamViec").ToList();
        var departments = active
            .Where(e => e.DepartmentId.HasValue && departmentNames.ContainsKey(e.DepartmentId.Value))
            .GroupBy(e => departmentNames[e.DepartmentId!.Value])
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new HeadcountPoint(g.Key, g.Count()))
            .ToList();

        var months = new List<HeadcountPoint>(6);
        var first = new DateOnly(today.Year, today.Month, 1);
        for (var offset = -5; offset <= 0; offset++)
        {
            var month = first.AddMonths(offset);
            var end = offset == 0 ? today : month.AddMonths(1).AddDays(-1);
            var count = employeeSnapshots.Count(e => e.HireDate <= end &&
                (e.Status == "DangLamViec" || e.TerminationDate > end));
            months.Add(new($"{month:MM/yyyy}", count));
        }

        var countToday = active.Count;
        var previousActive = active.Count(e => e.HireDate < first);
        return new WorkforceOverview(countToday, present, onLeave, late,
            Percent(countToday - previousActive, previousActive), Percent(present, countToday),
            onLeave - previousLeave, late - previousLate, departments, months);
    }
    private static decimal Percent(int numerator, int denominator) =>
        denominator == 0 ? 0 : Math.Round(numerator * 100m / denominator, 1);
}
