namespace HRM.Next.Domain.Personnel;

public sealed class ReviewPeriod
{
    public Guid Id { get; set; }
    public int? LegacyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsClosed { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class EmployeeReview
{
    public Guid Id { get; set; }
    public int? LegacyId { get; set; }
    public Guid ReviewPeriodId { get; set; }
    public Guid EmployeeId { get; set; }
    public decimal? KpiScore { get; set; }
    public decimal? DeadlineScore { get; set; }
    public decimal? AttendanceScore { get; set; }
    public decimal? AttendanceRate { get; set; }
    public decimal? HoursRate { get; set; }
    public decimal? PunctualityRate { get; set; }
    public decimal? HoursWorked { get; set; }
    public DateOnly? ReviewedOn { get; set; }
    public string? Notes { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public decimal? TotalScore => KpiScore is null && DeadlineScore is null && AttendanceScore is null
        ? null : Math.Round((KpiScore ?? 0) * 0.4m + (DeadlineScore ?? 0) * 0.3m + (AttendanceScore ?? 0) * 0.3m, 2);

    public string? CompletionStatus => TotalScore switch
    {
        null => null,
        >= 90m => "Hoàn thành vượt mức",
        >= 70m => "Hoàn thành",
        >= 50m => "Hoàn thành một phần",
        _ => "Chưa hoàn thành"
    };

    public decimal? PerformanceBonusRate => TotalScore switch
    {
        null => null,
        >= 95m => 0.25m,
        >= 85m => 0.15m,
        >= 75m => 0.08m,
        >= 65m => 0.03m,
        >= 50m => 0m,
        _ => -0.10m
    };
}
