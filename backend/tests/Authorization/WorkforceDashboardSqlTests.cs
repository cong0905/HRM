using System.Net;
using System.Net.Http.Json;
using HRM.Next.Api.Controllers;
using HRM.Next.Application.Authorization;
using HRM.Next.Application.Calendar;
using HRM.Next.Domain.Attendance;
using HRM.Next.Domain.Departments;
using HRM.Next.Domain.Personnel;
using HRM.Next.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HRM.Next.Tests.Integration;

public sealed partial class FoundationSqlTests
{
    [Fact]
    public async Task WorkforceDashboard_RequiresEmployeesReadOrAdmin_AndScopingMatchesCounts()
    {
        await sql.ResetAsync();
        await using var harness = new AuthHarness(sql.ConnectionString);
        harness.Clock.Advance(DateTimeOffset.Parse("2026-11-18T02:00:00Z") - harness.Clock.GetUtcNow());

        var admin = await CreateUserWithRolesAsync(harness, "dash-admin", HrmRoles.SystemAdmin);
        var hr = await CreateUserWithRolesAsync(harness, "dash-hr", HrmRoles.Hr);
        var worker1 = await CreateUserWithRolesAsync(harness, "dash-emp1", HrmRoles.Employee);
        var worker2 = await CreateUserWithRolesAsync(harness, "dash-emp2", HrmRoles.Employee);
        var worker3 = await CreateUserWithRolesAsync(harness, "dash-emp3", HrmRoles.Employee);

        var p1 = await CreateEmployeeProfileAsync(harness, worker1, "Dashboard One", "dash-p1");
        var p2 = await CreateEmployeeProfileAsync(harness, worker2, "Dashboard Two", "dash-p2");
        var p3 = await CreateEmployeeProfileAsync(harness, worker3, "Dashboard Three", "dash-p3");
        await AssignHrScopeAsync(harness, hr.Id, p1.Id);

        using (var calClient = await BearerClientAsync(harness, hr))
        using (var calCreated = await calClient.PostAsJsonAsync("/api/v1/work-calendars",
            new CreateCalendarVersionRequest(new(2026, 1, 1), CalendarMathTests.Definition("DASH-CAL"), "Dashboard fixture setup")))
            Assert.Equal(HttpStatusCode.Created, calCreated.StatusCode);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HrmDbContext>();
            var now = harness.Clock.GetUtcNow();
            var today = DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(7)).DateTime);
            var yesterday = today.AddDays(-1);
            var calId = await db.WorkCalendarVersions.Select(c => c.Id).FirstAsync();

            var deptEng = Department.Create("Kỹ thuật", now);
            var deptOps = Department.Create("Vận hành", now);
            db.Departments.AddRange(deptEng, deptOps);

            var e1 = await db.EmployeeProfiles.AsTracking().SingleAsync(e => e.Id == p1.Id);
            var e2 = await db.EmployeeProfiles.AsTracking().SingleAsync(e => e.Id == p2.Id);
            var e3 = await db.EmployeeProfiles.AsTracking().SingleAsync(e => e.Id == p3.Id);

            e1.DepartmentId = deptEng.Id;
            e1.HireDate = new DateOnly(2026, 9, 1);
            e1.Status = "DangLamViec";

            e2.DepartmentId = deptOps.Id;
            e2.HireDate = new DateOnly(2026, 11, 5);
            e2.Status = "DangLamViec";

            e3.DepartmentId = deptEng.Id;
            e3.HireDate = new DateOnly(2026, 7, 1);
            e3.TerminationDate = new DateOnly(2026, 10, 15);
            e3.Status = "DaNghiViec";

            db.AttendanceSummaries.AddRange(
                new AttendanceSummary
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = e1.Id,
                    BusinessDate = today,
                    CheckInUtc = new DateTimeOffset(today.ToDateTime(new TimeOnly(9, 0)), TimeSpan.FromHours(7)),
                    CalendarVersionId = calId,
                    CalendarDefinitionJson = "{}",
                    UpdatedAtUtc = now
                },
                new AttendanceSummary
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = e2.Id,
                    BusinessDate = today,
                    CheckInUtc = new DateTimeOffset(today.ToDateTime(new TimeOnly(8, 15)), TimeSpan.FromHours(7)),
                    CalendarVersionId = calId,
                    CalendarDefinitionJson = "{}",
                    UpdatedAtUtc = now
                },
                new AttendanceSummary
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = e1.Id,
                    BusinessDate = yesterday,
                    CheckInUtc = new DateTimeOffset(yesterday.ToDateTime(new TimeOnly(8, 45)), TimeSpan.FromHours(7)),
                    CalendarVersionId = calId,
                    CalendarDefinitionJson = "{}",
                    UpdatedAtUtc = now
                });

            db.LeaveRecords.AddRange(
                new LeaveRecord
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = e2.Id,
                    StartDate = today,
                    EndDate = today,
                    WorkingDays = 1m,
                    Status = "Approved",
                    Reason = "Dashboard test leave",
                    CreatedAtUtc = now
                },
                new LeaveRecord
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = e1.Id,
                    StartDate = yesterday,
                    EndDate = today,
                    WorkingDays = 2m,
                    Status = "Approved",
                    Reason = "Dashboard test cross-day leave",
                    CreatedAtUtc = now
                });

            await db.SaveChangesAsync();
        }

        using var empClient = await BearerClientAsync(harness, worker1);
        using (var denied = await empClient.GetAsync("/api/v1/dashboard/workforce"))
            await ProblemAsync(denied, HttpStatusCode.Forbidden);

        using var adminClient = await BearerClientAsync(harness, admin);
        var adminOverview = await adminClient.GetFromJsonAsync<WorkforceOverview>("/api/v1/dashboard/workforce");
        Assert.NotNull(adminOverview);
        Assert.Equal(2, adminOverview.Employees);
        Assert.Equal(2, adminOverview.Present);
        Assert.Equal(2, adminOverview.OnLeave);
        Assert.Equal(1, adminOverview.Late);
        Assert.Equal(100m, adminOverview.EmployeeGrowthPercent);
        Assert.Equal(100m, adminOverview.PresentPercent);
        Assert.Equal(1, adminOverview.LeaveChange);
        Assert.Equal(0, adminOverview.LateChange);
        Assert.Equal(6, adminOverview.Months.Count);
        Assert.Equal(
            [new HeadcountPoint("06/2026", 0), new HeadcountPoint("07/2026", 1), new HeadcountPoint("08/2026", 1),
             new HeadcountPoint("09/2026", 2), new HeadcountPoint("10/2026", 1), new HeadcountPoint("11/2026", 2)],
            adminOverview.Months);
        Assert.Equal([new HeadcountPoint("Kỹ thuật", 1), new HeadcountPoint("Vận hành", 1)], adminOverview.Departments);

        using var hrClient = await BearerClientAsync(harness, hr);
        var hrOverview = await hrClient.GetFromJsonAsync<WorkforceOverview>("/api/v1/dashboard/workforce");
        Assert.NotNull(hrOverview);
        Assert.Equal(1, hrOverview.Employees);
        Assert.Equal(1, hrOverview.Present);
        Assert.Equal(1, hrOverview.OnLeave);
        Assert.Equal(1, hrOverview.Late);
        Assert.Equal([new HeadcountPoint("Kỹ thuật", 1)], hrOverview.Departments);
    }
}
