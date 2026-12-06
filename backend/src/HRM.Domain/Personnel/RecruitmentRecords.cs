namespace HRM.Next.Domain.Personnel;

public sealed class JobPosting
{
    public Guid Id { get; set; }
    public int? LegacyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public Guid? DepartmentId { get; set; }
    public string? Description { get; set; }
    public string? Requirements { get; set; }
    public int Openings { get; set; }
    public decimal? MinSalary { get; set; }
    public decimal? MaxSalary { get; set; }
    public DateOnly? Deadline { get; set; }
    public string? Location { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset? PostedAt { get; set; }
    public Guid? PostedByEmployeeId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class Candidate
{
    public Guid Id { get; set; }
    public int? LegacyId { get; set; }
    public Guid JobPostingId { get; set; }
    public Guid? EmployeeProfileId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? ResumeUrl { get; set; }
    public string? CoverLetterUrl { get; set; }
    public string? Experience { get; set; }
    public string? Education { get; set; }
    public string? Skills { get; set; }
    public string? Classification { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateOnly AppliedOn { get; set; }
    public DateTimeOffset? AppliedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CandidateInterview
{
    public Guid Id { get; set; }
    public int? LegacyId { get; set; }
    public Guid CandidateId { get; set; }
    public Guid? InterviewerId { get; set; }
    public int Round { get; set; }
    public DateTimeOffset ScheduledAt { get; set; }
    public string? Location { get; set; }
    public string? Questions { get; set; }
    public string? Result { get; set; }
    public decimal? Score { get; set; }
    public string? Feedback { get; set; }
    public string Status { get; set; } = string.Empty;
    public byte[] RowVersion { get; set; } = [];
}
