namespace HRM.Next.Domain.Departments;

public sealed class Department
{
    private Department() { }

    public int? DesktopId { get; private set; }
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public string? Description { get; private set; }
    public string? Location { get; private set; }
    public string? Status { get; private set; }
    public decimal? Budget { get; private set; }
    public Guid? ManagerId { get; private set; }
    public DateOnly? FoundedOn { get; private set; }

    public void UpdateDetails(string? description, string? location, string? status, decimal? budget, Guid? managerId, DateOnly? foundedOn)
    {
        Description = Normalize(description);
        Location = Normalize(location);
        Status = Normalize(status);
        Budget = budget;
        ManagerId = managerId;
        FoundedOn = foundedOn;
    }

    public void LinkDesktop(int id) => DesktopId = id;

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static Department Create(string name, DateTimeOffset now)
    {
        var department = new Department { Id = Guid.NewGuid(), CreatedAtUtc = now.ToUniversalTime() };
        department.Rename(name);
        return department;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
            throw new DomainRuleException("department.invalid_name", "Tên phòng ban phải có từ 1 đến 100 ký tự.");
        Name = name.Trim();
    }
}
