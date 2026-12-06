using System.ComponentModel.DataAnnotations;
using HRM.Next.Api.Errors;
using HRM.Next.Application.Authorization;
using HRM.Next.Application.Common;
using HRM.Next.Application.Leave;
using HRM.Next.Application.Payroll;
using HRM.Next.Application.Personnel;
using HRM.Next.Infrastructure.Payroll;
using HRM.Next.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRM.Next.Api.Controllers;

public sealed record PersonalReviewResponse(Guid Id, string PeriodName, DateOnly StartDate, DateOnly EndDate,
    DateOnly? ReviewedOn, decimal? KpiScore, decimal? DeadlineScore, decimal? AttendanceScore,
    decimal? TotalScore, string? CompletionStatus);

[ApiController]
[Route("api/v1/me")]
[Authorize]
public sealed class PersonalController(ISecurityContext security, HrmDbContext db) : ControllerBase
{
    private ObjectResult ProblemResult(int status, string code) =>
        new(ApiProblems.Create(HttpContext, status, code)) { StatusCode = status, ContentTypes = { "application/problem+json" } };

    [HttpGet("performance", Name = "GetMyPerformance")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<PagedResult<PersonalReviewResponse>>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    public async Task<ActionResult<PagedResult<PersonalReviewResponse>>> GetPerformance(
        CancellationToken token, int page = 1, int pageSize = 20)
    {
        if (!security.HasPermission(HrmPermissions.PerformanceReadOwn))
            return ProblemResult(403, "authorization.denied");
        var employeeId = await security.GetEmployeeIdAsync(token);
        if (employeeId is not { } id) return ProblemResult(403, "authorization.employee_link_required");

        var request = PageRequest.Create(page, pageSize);
        var query = from review in db.EmployeeReviews.AsNoTracking()
                    join period in db.ReviewPeriods.AsNoTracking() on review.ReviewPeriodId equals period.Id
                    where review.EmployeeId == id && period.IsClosed
                    select new { Review = review, period.Name, period.StartDate, period.EndDate };
        var total = await query.LongCountAsync(token);
        var rows = await query.OrderByDescending(row => row.EndDate).ThenByDescending(row => row.StartDate)
            .ThenBy(row => row.Review.Id).Skip(request.Offset).Take(request.PageSize).ToListAsync(token);
        return Ok(new PagedResult<PersonalReviewResponse>(rows.Select(row => new PersonalReviewResponse(
            row.Review.Id, row.Name, row.StartDate, row.EndDate, row.Review.ReviewedOn, row.Review.KpiScore,
            row.Review.DeadlineScore, row.Review.AttendanceScore, row.Review.TotalScore, row.Review.CompletionStatus))
            .ToList(), request.Page, request.PageSize, total));
    }

    [HttpGet("profile", Name = "GetMyProfile")]
    [ProducesResponseType<EmployeeProfileResponse>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<ActionResult<EmployeeProfileResponse>> GetProfile(CancellationToken token)
    {
        var userId = security.CurrentUserId;
        if (!userId.HasValue) return ProblemResult(401, "auth.invalid");

        var profile = await db.EmployeeProfiles.AsNoTracking()
            .SingleOrDefaultAsync(e => e.UserId == userId.Value, token);

        if (profile is null) return ProblemResult(404, "employee.not_found");

        return Ok(new EmployeeProfileResponse(
            profile.Id,
            profile.UserId,
            profile.FullName,
            profile.CitizenId,
            profile.Phone,
            profile.Address,
            profile.DepartmentId,
            profile.EmployeeCode,
            profile.Email,
            profile.DateOfBirth,
            profile.Gender,
            profile.MaritalStatus,
            profile.PositionId,
            profile.HireDate,
            profile.TerminationDate,
            profile.Status,
            profile.RowVersion.Length > 0 ? Convert.ToBase64String(profile.RowVersion) : null));
    }

    [HttpGet("leave-requests", Name = "GetMyLeaveRequests")]
    [ProducesResponseType<PagedResult<LeaveRecordResponse>>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    public async Task<ActionResult<PagedResult<LeaveRecordResponse>>> GetLeaveRequests(
        CancellationToken token,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20)
    {
        var employeeId = await security.GetEmployeeIdAsync(token);
        if (!employeeId.HasValue) return ProblemResult(403, "authorization.employee_link_required");

        var query = db.LeaveRecords.AsNoTracking().Where(l => l.EmployeeId == employeeId.Value);
        var total = await query.LongCountAsync(token);
        var offset = (page - 1) * pageSize;

        var list = await query
            .OrderByDescending(l => l.CreatedAtUtc)
            .Skip(offset)
            .Take(pageSize)
            .Select(l => new LeaveRecordResponse(
                l.Id,
                l.EmployeeId,
                l.StartDate,
                l.EndDate,
                l.Reason,
                l.Status,
                l.ApproverId,
                l.CreatedAtUtc,
                l.WorkingDays,
                l.RowVersion.Length > 0 ? Convert.ToBase64String(l.RowVersion) : null,
                l.DecisionReason,
                l.DecidedAtUtc,
                l.CancelledAtUtc,
                l.CancellationReason,
                l.LeaveTypeCode))
            .ToListAsync(token);

        return Ok(new PagedResult<LeaveRecordResponse>(list, page, pageSize, total));
    }

    [HttpGet("leave-balances", Name = "GetMyLeaveBalances")]
    [ProducesResponseType<IReadOnlyList<LeaveBalanceResponse>>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    public async Task<ActionResult<IReadOnlyList<LeaveBalanceResponse>>> GetLeaveBalances(
        CancellationToken token,
        [FromQuery] int? year = null)
    {
        var employeeId = await security.GetEmployeeIdAsync(token);
        if (!employeeId.HasValue) return ProblemResult(403, "authorization.employee_link_required");

        var query = db.LeaveBalances.AsNoTracking().Where(b => b.EmployeeId == employeeId.Value);
        if (year.HasValue) query = query.Where(b => b.Year == year.Value);

        var list = await query
            .OrderByDescending(b => b.Year)
            .Select(b => new LeaveBalanceResponse(
                b.Id,
                b.EmployeeId,
                b.Year,
                b.AllocatedDays,
                b.UsedDays,
                b.RemainingDays,
                b.UpdatedAtUtc,
                b.RowVersion.Length > 0 ? Convert.ToBase64String(b.RowVersion) : string.Empty))
            .ToListAsync(token);

        return Ok(list);
    }

    [HttpGet("payslips", Name = "GetMyPayslips")]
    [ProducesResponseType<PagedResult<PayslipResponse>>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    public async Task<ActionResult<PagedResult<PayslipResponse>>> GetPayslips(
        CancellationToken token,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20)
    {
        var employeeId = await security.GetEmployeeIdAsync(token);
        if (!employeeId.HasValue) return ProblemResult(403, "authorization.employee_link_required");

        var query = PayrollReadService.EmployeeVisibleSlips(db, db.Payslips.AsNoTracking())
            .Where(p => p.EmployeeId == employeeId.Value);
        var total = await query.LongCountAsync(token);
        var offset = (page - 1) * pageSize;

        var list = await query
            .Join(db.PayrollPeriods, slip => slip.PeriodId, period => period.Id,
                (slip, period) => new { Slip = slip, period.PeriodCode, PeriodStatus = period.Status })
            .OrderByDescending(row => row.Slip.PublishedAtUtc)
            .ThenByDescending(row => row.Slip.Id)
            .Skip(offset)
            .Take(pageSize)
            .Select(row => new PayslipResponse(
                row.Slip.Id,
                row.Slip.PeriodId,
                row.Slip.EmployeeId,
                row.Slip.Amount,
                row.PeriodStatus == "Locked" ? "Locked" : row.Slip.Status,
                row.Slip.PublishedAtUtc,
                row.PeriodCode))
            .ToListAsync(token);

        return Ok(new PagedResult<PayslipResponse>(list, page, pageSize, total));
    }
}

