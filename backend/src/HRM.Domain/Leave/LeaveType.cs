namespace HRM.Next.Domain.Leave;

public sealed record LeaveType(string Code, string Label, bool Paid, bool UsesAnnualBalance)
{
    public static readonly IReadOnlyList<LeaveType> All =
    [
        new("Annual", "Phép năm", true, true),
        new("Sick", "Phép ốm", true, false),
        new("Unpaid", "Phép không lương", false, false),
        new("Personal", "Nghỉ việc riêng", true, false),
        new("Maternity", "Nghỉ thai sản", true, false)
    ];

    public static LeaveType Find(string code) => All.FirstOrDefault(type => type.Code == code)
        ?? throw new DomainRuleException("leave.invalid_type", "Loại nghỉ phép không hợp lệ.");
}
