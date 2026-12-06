using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Text.Json;
using HRM.Next.Application.Authorization;
using HRM.Next.Application.Common;
using HRM.Next.Domain.Personnel;
using HRM.Next.Domain.Calendar;
using HRM.Next.Infrastructure.Persistence;
using HRM.Next.Infrastructure.Payroll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRM.Next.Api.Controllers;

public sealed record ReviewPeriodInput([Required, StringLength(160)] string Name,
    DateOnly StartDate, DateOnly EndDate, bool IsClosed, byte[]? RowVersion = null);

public sealed record EmployeeReviewInput(Guid EmployeeId, Guid ReviewPeriodId,
    [Range(typeof(decimal), "0", "100")] decimal? KpiScore = null,
    [Range(typeof(decimal), "0", "100")] decimal? DeadlineScore = null,
    [Range(typeof(decimal), "0", "100")] decimal? AttendanceScore = null,
    [StringLength(4000)] string? Notes = null, byte[]? RowVersion = null,
    DateOnly? ReviewedOn = null, bool UseAttendance = false);

public sealed record PersonnelLookup(Guid Id, string Label, string EmployeeCode);
public sealed record ReviewAttendance(decimal AttendanceScore, decimal AttendanceRate, decimal HoursRate,
    decimal PunctualityRate, decimal HoursWorked);

[ApiController]
[Route("api/v1/performance")]
[Authorize(Policy = HrmPolicies.PerformanceManage)]
public sealed class PerformanceController(HrmDbContext db, ISecurityContext security, TimeProvider clock)
    : PersonnelRecordsController(db, security, clock)
{
    [HttpGet("periods")]
    public Task<PagedResult<ReviewPeriod>> ListPeriods(CancellationToken token, int page = 1, int pageSize = 20, string? search = null)
    {
        var term = Optional(search);
        return Page(Db.ReviewPeriods.AsNoTracking().Where(x => term == null || x.Name.Contains(term))
            .OrderByDescending(x => x.StartDate).ThenBy(x => x.Id), page, pageSize, token);
    }

    [HttpPost("periods")]
    [ProducesResponseType<ReviewPeriod>(201)]
    public Task<ActionResult<ReviewPeriod>> CreatePeriod(ReviewPeriodInput input, CancellationToken token) => WritePeriod(null, input, token);

    [HttpPut("periods/{id:guid}")]
    public Task<ActionResult<ReviewPeriod>> UpdatePeriod(Guid id, ReviewPeriodInput input, CancellationToken token) => WritePeriod(id, input, token);

    [HttpDelete("periods/{id:guid}")]
    [ProducesResponseType(204)]
    public Task<IActionResult> DeletePeriod(Guid id, string rowVersion, CancellationToken token) => Remove(Db.ReviewPeriods, id, rowVersion, token);

    [HttpGet("reviews")]
    public Task<PagedResult<EmployeeReview>> ListReviews(CancellationToken token, int page = 1, int pageSize = 20,
        string? search = null, Guid? periodId = null)
    {
        var term = Optional(search);
        var query = Db.EmployeeReviews.AsNoTracking().Where(x => periodId == null || x.ReviewPeriodId == periodId);
        return Page(query.Where(x => term == null || Db.EmployeeProfiles.Any(employee => employee.Id == x.EmployeeId &&
                (employee.FullName.Contains(term) || employee.EmployeeCode.Contains(term))))
            .OrderBy(x => x.ReviewPeriodId).ThenBy(x => x.EmployeeId), page, pageSize, token);
    }

    [HttpPost("reviews")]
    [ProducesResponseType<EmployeeReview>(201)]
    public Task<ActionResult<EmployeeReview>> CreateReview(EmployeeReviewInput input, CancellationToken token) => WriteReview(null, input, token);

    [HttpGet("attendance")]
    public async Task<ActionResult<ReviewAttendance>> CalculateAttendance(Guid employeeId, Guid periodId, CancellationToken token)
    {
        var period = await Db.ReviewPeriods.FirstOrDefaultAsync(x => x.Id == periodId, token);
        if (period is null || !await Db.EmployeeProfiles.AnyAsync(x => x.Id == employeeId, token)) return NotFound();
        return await ReadAttendance(employeeId, period, token);
    }

    private async Task<ReviewAttendance> ReadAttendance(Guid employeeId, ReviewPeriod period, CancellationToken token)
    {
        if (period.EndDate.DayNumber - period.StartDate.DayNumber >= 366)
            throw new RequestValidationException("performance.period_too_long", "Chọn kỳ đánh giá dài tối đa 366 ngày để tính chuyên cần.");
        var calendars = await Db.WorkCalendarVersions.Where(x => x.EffectiveFrom <= period.StartDate)
            .OrderByDescending(x => x.EffectiveFrom).Take(1).ToListAsync(token);
        if (calendars.Count == 0)
            throw new RequestValidationException("performance.calendar_missing", "Chưa có lịch làm việc cho kỳ đánh giá này.");
        calendars.AddRange(await Db.WorkCalendarVersions.Where(x => x.EffectiveFrom > period.StartDate && x.EffectiveFrom <= period.EndDate)
            .OrderBy(x => x.EffectiveFrom).ToListAsync(token));
        var definitions = calendars.Select(calendar => (calendar.EffectiveFrom,
            Definition: JsonSerializer.Deserialize<WorkCalendarDefinition>(calendar.DefinitionJson)!)).ToList();
        var workDays = new Dictionary<DateOnly, decimal>();
        for (var day = period.StartDate.DayNumber; day <= period.EndDate.DayNumber; day++)
        {
            var date = DateOnly.FromDayNumber(day);
            var minutes = CalendarMath.StandardMinutes(definitions.Last(x => x.EffectiveFrom <= date).Definition, date);
            if (minutes > 0) workDays.Add(date, minutes);
        }
        var entries = (await Db.AttendanceSummaries.Where(x => x.EmployeeId == employeeId &&
            x.BusinessDate >= period.StartDate && x.BusinessDate <= period.EndDate).ToListAsync(token))
            .Where(x => workDays.ContainsKey(x.BusinessDate)).ToList();
        static decimal Rate(decimal value, decimal total) => total > 0 ? Math.Min(100, value * 100 / total) : 0;
        var attendance = Rate(entries.Count, workDays.Count);
        var workedMinutes = entries.Sum(row => row.EligibleMinutes);
        var hours = Rate(workedMinutes, workDays.Values.Sum());
        var onTime = Rate(entries.Count(row => row.LateMinutes == 0), entries.Count);
        return new ReviewAttendance(Math.Round(.4m * attendance + .4m * hours + .2m * onTime, 2),
            Math.Round(attendance, 2), Math.Round(hours, 2), Math.Round(onTime, 2), Math.Round(workedMinutes / 60m, 2));
    }

    [HttpGet("reviews/export")]
    [Produces("text/csv")]
    public async Task<IActionResult> ExportReviews(CancellationToken token)
    {
        var data = await (from review in Db.EmployeeReviews.AsNoTracking()
            join employee in Db.EmployeeProfiles on review.EmployeeId equals employee.Id
            join period in Db.ReviewPeriods on review.ReviewPeriodId equals period.Id
            orderby period.StartDate descending, employee.FullName, employee.Id
            select new { Review = review, employee.EmployeeCode, employee.FullName, Period = period.Name }).ToListAsync(token);
        var csv = new StringBuilder("\uFEFFMã nhân viên,Họ tên,Kỳ đánh giá,KPI,Đúng hạn,Chuyên cần,Điểm tổng,Nhận xét,Ngày đánh giá,Giờ làm việc,Tỷ lệ đi làm,Tỷ lệ giờ làm,Tỷ lệ đúng giờ,Tiến độ,Hệ số thưởng\r\n");
        static string Number(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";
        foreach (var row in data)
        {
            csv.AppendJoin(',', PayrollReadService.CsvText(row.EmployeeCode), PayrollReadService.CsvText(row.FullName),
                PayrollReadService.CsvText(row.Period), Number(row.Review.KpiScore), Number(row.Review.DeadlineScore),
                Number(row.Review.AttendanceScore), Number(row.Review.TotalScore), PayrollReadService.CsvText(row.Review.Notes ?? ""),
                row.Review.ReviewedOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "", Number(row.Review.HoursWorked),
                Number(row.Review.AttendanceRate), Number(row.Review.HoursRate), Number(row.Review.PunctualityRate),
                PayrollReadService.CsvText(row.Review.CompletionStatus ?? ""), Number(row.Review.PerformanceBonusRate));
            csv.Append("\r\n");
        }
        Response.Headers.CacheControl = "no-store";
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8", "danh-gia-hieu-suat.csv");
    }

    [HttpPut("reviews/{id:guid}")]
    public Task<ActionResult<EmployeeReview>> UpdateReview(Guid id, EmployeeReviewInput input, CancellationToken token) => WriteReview(id, input, token);

    [HttpDelete("reviews/{id:guid}")]
    [ProducesResponseType(204)]
    public Task<IActionResult> DeleteReview(Guid id, string rowVersion, CancellationToken token) =>
        Remove(Db.EmployeeReviews, id, rowVersion, token, review => IsOpen(review.ReviewPeriodId, token));

    private Task<ActionResult<ReviewPeriod>> WritePeriod(Guid? id, ReviewPeriodInput input, CancellationToken token)
    {
        if (input.StartDate == default || input.StartDate > input.EndDate)
            throw new RequestValidationException("performance.period_dates", "Ngày kết thúc phải từ ngày bắt đầu trở đi.");
        return Save(Db.ReviewPeriods, id, input.RowVersion, key => new ReviewPeriod { Id = key }, period =>
        {
            period.Name = input.Name.Trim(); period.StartDate = input.StartDate;
            period.EndDate = input.EndDate; period.IsClosed = input.IsClosed;
        }, token);
    }

    private Task<ActionResult<EmployeeReview>> WriteReview(Guid? id, EmployeeReviewInput input, CancellationToken token) =>
        Save(Db.EmployeeReviews, id, input.RowVersion, key => new EmployeeReview { Id = key }, review =>
        {
            if (id.HasValue && (review.ReviewPeriodId != input.ReviewPeriodId || review.EmployeeId != input.EmployeeId))
                throw new RequestValidationException("performance.review_identity", "Kỳ đánh giá và nhân viên đã gắn với bản ghi này.");
            review.ReviewPeriodId = input.ReviewPeriodId; review.EmployeeId = input.EmployeeId;
            review.KpiScore = input.KpiScore; review.DeadlineScore = input.DeadlineScore;
            review.Notes = Optional(input.Notes);
        }, token, review => PrepareReview(review, input, token));

    private async Task<bool> PrepareReview(EmployeeReview review, EmployeeReviewInput input, CancellationToken token)
    {
        var period = await Db.ReviewPeriods.AsNoTracking().SingleOrDefaultAsync(x => x.Id == review.ReviewPeriodId, token);
        if (period is null || period.IsClosed) return false;

        if (input.ReviewedOn is { } date)
        {
            if (date < period.StartDate || date > period.EndDate)
                throw new RequestValidationException("performance.review_date", "Ngày đánh giá phải nằm trong kỳ đánh giá.");
            review.ReviewedOn = date;
        }
        else if (review.ReviewedOn is null)
        {
            var today = CalendarMath.BusinessDate(UtcNow);
            review.ReviewedOn = today < period.StartDate ? period.StartDate : today > period.EndDate ? period.EndDate : today;
        }

        if (input.UseAttendance)
        {
            if (!await Db.EmployeeProfiles.AnyAsync(x => x.Id == review.EmployeeId, token))
                throw new RequestValidationException("performance.employee_missing", "Không tìm thấy nhân viên được đánh giá.");
            var attendance = await ReadAttendance(review.EmployeeId, period, token);
            review.AttendanceScore = attendance.AttendanceScore;
            review.AttendanceRate = attendance.AttendanceRate;
            review.HoursRate = attendance.HoursRate;
            review.PunctualityRate = attendance.PunctualityRate;
            review.HoursWorked = attendance.HoursWorked;
        }
        else if (review.AttendanceScore != input.AttendanceScore)
        {
            review.AttendanceScore = input.AttendanceScore;
            review.AttendanceRate = review.HoursRate = review.PunctualityRate = review.HoursWorked = null;
        }
        return true;
    }

    private Task<bool> IsOpen(Guid periodId, CancellationToken token) =>
        Db.ReviewPeriods.AnyAsync(period => period.Id == periodId && !period.IsClosed, token);
}

[ApiController]
[Authorize]
[Route("api/v1/personnel-lookups")]
public sealed class PersonnelLookupsController(HrmDbContext db, ISecurityContext security, TimeProvider clock)
    : PersonnelRecordsController(db, security, clock)
{
    [HttpGet("employees")]
    public async Task<ActionResult<PagedResult<PersonnelLookup>>> Employees(CancellationToken token, int page = 1, int pageSize = 20)
    {
        if (!Security.HasPermission(HrmPermissions.PerformanceManage) && !Security.HasPermission(HrmPermissions.RecruitmentManage))
            return Forbid();
        return await Page(Db.EmployeeProfiles.AsNoTracking().OrderBy(x => x.FullName).ThenBy(x => x.Id)
            .Select(x => new PersonnelLookup(x.Id, x.FullName + " · " + x.EmployeeCode, x.EmployeeCode)), page, pageSize, token);
    }
}
