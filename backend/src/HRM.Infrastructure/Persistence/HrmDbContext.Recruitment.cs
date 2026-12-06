using HRM.Next.Domain.Departments;
using HRM.Next.Domain.Personnel;
using Microsoft.EntityFrameworkCore;

namespace HRM.Next.Infrastructure.Persistence;

public sealed partial class HrmDbContext
{
    public DbSet<JobPosting> JobPostings => Set<JobPosting>();
    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<CandidateInterview> CandidateInterviews => Set<CandidateInterview>();
    public DbSet<ReviewPeriod> ReviewPeriods => Set<ReviewPeriod>();
    public DbSet<EmployeeReview> EmployeeReviews => Set<EmployeeReview>();

    private static void ConfigureRecruitmentAndPerformance(ModelBuilder model)
    {
        var jobs = model.Entity<JobPosting>();
        jobs.ToTable("JobPostings", "personnel");
        jobs.Property(x => x.Title).HasMaxLength(200);
        jobs.Property(x => x.Status).HasMaxLength(30);
        jobs.Property(x => x.MinSalary).HasPrecision(18, 2);
        jobs.Property(x => x.MaxSalary).HasPrecision(18, 2);
        jobs.Property(x => x.RowVersion).IsRowVersion();
        jobs.HasIndex(x => x.LegacyId).IsUnique().HasFilter("[LegacyId] IS NOT NULL");
        jobs.HasOne<Department>().WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        jobs.HasOne<EmployeeProfile>().WithMany().HasForeignKey(x => x.PostedByEmployeeId).OnDelete(DeleteBehavior.Restrict);

        var candidates = model.Entity<Candidate>();
        candidates.ToTable("Candidates", "personnel");
        candidates.Property(x => x.FullName).HasMaxLength(200);
        candidates.Property(x => x.Email).HasMaxLength(256);
        candidates.Property(x => x.Status).HasMaxLength(30);
        candidates.Property(x => x.RowVersion).IsRowVersion();
        candidates.HasIndex(x => x.LegacyId).IsUnique().HasFilter("[LegacyId] IS NOT NULL");
        candidates.HasIndex(x => x.EmployeeProfileId).IsUnique().HasFilter("[EmployeeProfileId] IS NOT NULL");
        candidates.HasOne<JobPosting>().WithMany().HasForeignKey(x => x.JobPostingId).OnDelete(DeleteBehavior.Restrict);
        candidates.HasOne<EmployeeProfile>().WithMany().HasForeignKey(x => x.EmployeeProfileId).OnDelete(DeleteBehavior.Restrict);

        var interviews = model.Entity<CandidateInterview>();
        interviews.ToTable("CandidateInterviews", "personnel");
        interviews.Property(x => x.Status).HasMaxLength(30);
        interviews.Property(x => x.Score).HasPrecision(5, 2);
        interviews.Property(x => x.RowVersion).IsRowVersion();
        interviews.HasIndex(x => x.LegacyId).IsUnique().HasFilter("[LegacyId] IS NOT NULL");
        interviews.HasOne<Candidate>().WithMany().HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Restrict);
        interviews.HasOne<EmployeeProfile>().WithMany().HasForeignKey(x => x.InterviewerId).OnDelete(DeleteBehavior.Restrict);
        interviews.HasIndex(x => new { x.CandidateId, x.Round }).IsUnique();

        var periods = model.Entity<ReviewPeriod>();
        periods.ToTable("ReviewPeriods", "personnel");
        periods.Property(x => x.Name).HasMaxLength(160);
        periods.Property(x => x.RowVersion).IsRowVersion();
        periods.HasIndex(x => x.LegacyId).IsUnique();

        var reviews = model.Entity<EmployeeReview>();
        reviews.ToTable("EmployeeReviews", "personnel");
        reviews.Property(x => x.KpiScore).HasPrecision(5, 2);
        reviews.Property(x => x.DeadlineScore).HasPrecision(5, 2);
        reviews.Property(x => x.AttendanceScore).HasPrecision(5, 2);
        reviews.Property(x => x.AttendanceRate).HasPrecision(5, 2);
        reviews.Property(x => x.HoursRate).HasPrecision(5, 2);
        reviews.Property(x => x.PunctualityRate).HasPrecision(5, 2);
        reviews.Property(x => x.HoursWorked).HasPrecision(7, 2);
        reviews.Property(x => x.RowVersion).IsRowVersion();
        reviews.HasOne<ReviewPeriod>().WithMany().HasForeignKey(x => x.ReviewPeriodId).OnDelete(DeleteBehavior.Restrict);
        reviews.HasOne<EmployeeProfile>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        reviews.HasIndex(x => new { x.ReviewPeriodId, x.EmployeeId }).IsUnique();
        reviews.HasIndex(x => x.LegacyId).IsUnique();
    }
}
