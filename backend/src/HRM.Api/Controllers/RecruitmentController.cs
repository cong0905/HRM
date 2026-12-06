using System.ComponentModel.DataAnnotations;
using HRM.Next.Application.Authorization;
using HRM.Next.Application.Common;
using HRM.Next.Domain.Personnel;
using HRM.Next.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRM.Next.Api.Controllers;

public sealed record JobPostingInput(
    [Required, StringLength(200)] string Title, [Range(1, 10000)] int Openings,
    [Required, AllowedValues("open", "paused", "closed", "completed")] string Status,
    Guid? DepartmentId = null, [StringLength(4000)] string? Description = null,
    [StringLength(4000)] string? Requirements = null, [StringLength(250)] string? Location = null,
    [Range(typeof(decimal), "0", "9999999999999999")] decimal? MinSalary = null,
    [Range(typeof(decimal), "0", "9999999999999999")] decimal? MaxSalary = null,
    DateOnly? Deadline = null, byte[]? RowVersion = null);

public sealed record CandidateInput(
    Guid JobPostingId, [Required, StringLength(200)] string FullName, DateOnly AppliedOn,
    [Required, AllowedValues("applied", "screening", "interview", "interviewed", "hired", "rejected", "offer_declined")] string Status,
    [EmailAddress, StringLength(256)] string? Email = null, [StringLength(40)] string? Phone = null,
    [StringLength(2000)] string? ResumeUrl = null, [StringLength(2000)] string? CoverLetterUrl = null,
    [StringLength(2000)] string? Experience = null, [StringLength(1000)] string? Education = null,
    [StringLength(1000)] string? Skills = null, [StringLength(100)] string? Classification = null,
    [StringLength(4000)] string? Notes = null, byte[]? RowVersion = null);

public sealed record InterviewInput(
    Guid CandidateId, [Range(1, 100)] int Round, DateTimeOffset ScheduledAt,
    [Required, AllowedValues("scheduled", "completed", "cancelled")] string Status,
    Guid? InterviewerId = null, [StringLength(250)] string? Location = null,
    [StringLength(4000)] string? Questions = null, [AllowedValues("passed", "failed", "pending", null)] string? Result = null,
    [Range(typeof(decimal), "0", "100")] decimal? Score = null,
    [StringLength(4000)] string? Feedback = null, byte[]? RowVersion = null);

[ApiController]
[Route("api/v1/recruitment")]
[Authorize(Policy = HrmPolicies.RecruitmentManage)]
public sealed class RecruitmentController(HrmDbContext db, ISecurityContext security, TimeProvider clock)
    : PersonnelRecordsController(db, security, clock)
{
    [HttpGet("jobs")]
    public Task<PagedResult<JobPosting>> ListJobs(CancellationToken token, int page = 1, int pageSize = 20, string? search = null)
    {
        var term = Optional(search);
        return Page(Db.JobPostings.AsNoTracking().Where(x => term == null || x.Title.Contains(term))
            .OrderBy(x => x.Title).ThenBy(x => x.Id), page, pageSize, token);
    }

    [HttpPost("jobs")]
    [ProducesResponseType<JobPosting>(201)]
    public Task<ActionResult<JobPosting>> CreateJob(JobPostingInput input, CancellationToken token) => WriteJob(null, input, token);

    [HttpPut("jobs/{id:guid}")]
    public Task<ActionResult<JobPosting>> UpdateJob(Guid id, JobPostingInput input, CancellationToken token) => WriteJob(id, input, token);

    [HttpDelete("jobs/{id:guid}")]
    [ProducesResponseType(204)]
    public Task<IActionResult> DeleteJob(Guid id, string rowVersion, CancellationToken token) => Remove(Db.JobPostings, id, rowVersion, token);

    [HttpGet("candidates")]
    public Task<PagedResult<Candidate>> ListCandidates(CancellationToken token, int page = 1, int pageSize = 20, string? search = null)
    {
        var term = Optional(search);
        return Page(Db.Candidates.AsNoTracking().Where(x => term == null || x.FullName.Contains(term) || (x.Email != null && x.Email.Contains(term)))
            .OrderBy(x => x.FullName).ThenBy(x => x.Id), page, pageSize, token);
    }

    [HttpPost("candidates")]
    [ProducesResponseType<Candidate>(201)]
    public Task<ActionResult<Candidate>> CreateCandidate(CandidateInput input, CancellationToken token) => WriteCandidate(null, input, token);

    [HttpPut("candidates/{id:guid}")]
    public Task<ActionResult<Candidate>> UpdateCandidate(Guid id, CandidateInput input, CancellationToken token) => WriteCandidate(id, input, token);

    [HttpDelete("candidates/{id:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> DeleteCandidate(Guid id, string rowVersion, CancellationToken token)
    {
        if (await AlreadyEmployedAsync(id, token)) return EmployedConflict();
        return await Remove(Db.Candidates, id, rowVersion, token);
    }

    [HttpGet("interviews")]
    public Task<PagedResult<CandidateInterview>> ListInterviews(CancellationToken token, int page = 1, int pageSize = 20, string? search = null)
    {
        var term = Optional(search);
        return Page(Db.CandidateInterviews.AsNoTracking().Where(x => term == null ||
            Db.Candidates.Any(candidate => candidate.Id == x.CandidateId && candidate.FullName.Contains(term)))
            .OrderByDescending(x => x.ScheduledAt).ThenBy(x => x.Id), page, pageSize, token);
    }

    [HttpPost("interviews")]
    [ProducesResponseType<CandidateInterview>(201)]
    public Task<ActionResult<CandidateInterview>> CreateInterview(InterviewInput input, CancellationToken token) => WriteInterview(null, input, token);

    [HttpPut("interviews/{id:guid}")]
    public Task<ActionResult<CandidateInterview>> UpdateInterview(Guid id, InterviewInput input, CancellationToken token) => WriteInterview(id, input, token);

    [HttpDelete("interviews/{id:guid}")]
    [ProducesResponseType(204)]
    public Task<IActionResult> DeleteInterview(Guid id, string rowVersion, CancellationToken token) => Remove(Db.CandidateInterviews, id, rowVersion, token);

    private async Task<ActionResult<JobPosting>> WriteJob(Guid? id, JobPostingInput input, CancellationToken token)
    {
        if (input.MinSalary > input.MaxSalary)
            throw new RequestValidationException("recruitment.salary_range", "Lương tối đa phải lớn hơn hoặc bằng lương tối thiểu.");
        var author = id.HasValue ? null : await Security.GetEmployeeIdAsync(token);
        return await Save(Db.JobPostings, id, input.RowVersion,
            key => new JobPosting { Id = key, PostedAt = UtcNow, PostedByEmployeeId = author }, job =>
        {
            job.Title = input.Title.Trim(); job.Openings = input.Openings; job.Status = input.Status;
            job.DepartmentId = input.DepartmentId; job.Description = Optional(input.Description);
            job.Requirements = Optional(input.Requirements); job.Location = Optional(input.Location);
            job.MinSalary = input.MinSalary; job.MaxSalary = input.MaxSalary; job.Deadline = input.Deadline;
        }, token);
    }

    private async Task<ActionResult<Candidate>> WriteCandidate(Guid? id, CandidateInput input, CancellationToken token)
    {
        if (id is { } candidateId && await AlreadyEmployedAsync(candidateId, token)) return EmployedConflict();
        return await Save(Db.Candidates, id, input.RowVersion, key => new Candidate { Id = key }, candidate =>
        {
            candidate.JobPostingId = input.JobPostingId; candidate.FullName = input.FullName.Trim();
            if (candidate.AppliedOn != input.AppliedOn) candidate.AppliedAt = null;
            candidate.AppliedOn = input.AppliedOn; candidate.Status = input.Status; candidate.Email = Optional(input.Email);
            candidate.Phone = Optional(input.Phone); candidate.ResumeUrl = Optional(input.ResumeUrl);
            candidate.CoverLetterUrl = Optional(input.CoverLetterUrl); candidate.Experience = Optional(input.Experience);
            candidate.Education = Optional(input.Education); candidate.Skills = Optional(input.Skills);
            candidate.Classification = Optional(input.Classification); candidate.Notes = Optional(input.Notes);
        }, token);
    }

    private Task<bool> AlreadyEmployedAsync(Guid id, CancellationToken token) =>
        Db.Candidates.AnyAsync(candidate => candidate.Id == id && candidate.EmployeeProfileId != null, token);

    private ObjectResult EmployedConflict() =>
        Problem(detail: "Ứng viên đã chuyển thành nhân viên. Hãy chỉnh sửa trong hồ sơ nhân viên.", statusCode: 409);

    private Task<ActionResult<CandidateInterview>> WriteInterview(Guid? id, InterviewInput input, CancellationToken token) =>
        Save(Db.CandidateInterviews, id, input.RowVersion, key => new CandidateInterview { Id = key }, interview =>
        {
            interview.CandidateId = input.CandidateId; interview.Round = input.Round; interview.ScheduledAt = input.ScheduledAt;
            interview.Status = input.Status; interview.InterviewerId = input.InterviewerId; interview.Location = Optional(input.Location);
            interview.Questions = Optional(input.Questions); interview.Result = input.Result;
            interview.Score = input.Score; interview.Feedback = Optional(input.Feedback);
        }, token);
}
