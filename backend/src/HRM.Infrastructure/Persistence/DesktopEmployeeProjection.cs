using HRM.Next.Domain;
using HRM.Next.Domain.Personnel;
using Microsoft.EntityFrameworkCore;

namespace HRM.Next.Infrastructure.Persistence;

public sealed class DesktopEmployeeProjection(HrmDbContext db, DesktopDepartmentProjection departments)
{
    public bool Enabled => departments.Enabled;

    private async Task<(int? Department, int? Position)> ResolveOrganizationAsync(EmployeeProfile profile, CancellationToken token)
    {
        int? department = null, position = null;
        if (profile.DepartmentId is Guid departmentId)
        {
            department = await db.Departments.Where(d => d.Id == departmentId).Select(d => d.DesktopId).SingleOrDefaultAsync(token);
            if (!department.HasValue) throw new DomainRuleException("employees.desktop_department_unlinked", "Phòng ban chưa có mã Windows.");
        }
        if (profile.PositionId is Guid positionId)
        {
            var ids = await db.Database.SqlQuery<int>($"""
                SELECT legacy.MaChucVu AS Value
                FROM dbo.ChucVu legacy
                JOIN personnel.Positions currentPosition ON currentPosition.Name = LTRIM(RTRIM(legacy.TenChucVu))
                WHERE currentPosition.Id = {positionId}
                """).ToListAsync(token);
            if (ids.Count != 1) throw new DomainRuleException("employees.desktop_position_unlinked", "Chức vụ chưa có mã Windows duy nhất.");
            position = ids[0];
        }
        return (department, position);
    }

    public static void Validate(EmployeeProfile profile)
    {
        if (profile.DateOfBirth is null || profile.HireDate is null ||
            profile.CitizenId.Length > 12 || profile.Email.Length > 100 || profile.Phone.Length > 15 ||
            profile.Address.Length > 300 || profile.Gender?.Length > 10 || profile.MaritalStatus?.Length > 20)
            throw new DomainRuleException("employees.desktop_limits", "Hồ sơ phải có ngày sinh, ngày vào làm và phù hợp với độ dài trường của Windows.");
    }

    public async Task<string> CreateAsync(EmployeeProfile profile, decimal monthlyBase, CancellationToken token)
    {
        Validate(profile);
        var (department, position) = await ResolveOrganizationAsync(profile, token);
        var codes = await db.Database.SqlQuery<string>($"""
            INSERT dbo.NhanVien
                (HoTen, NgaySinh, GioiTinh, CCCD, DiaChi, SoDienThoai, Email, TinhTrangHonNhan,
                 MaPhongBan, MaChucVu, NgayVaoLam, MucLuong, TrangThai, NgayTao, NgayCapNhat)
            OUTPUT inserted.MaNV AS Value
            VALUES ({profile.FullName}, {profile.DateOfBirth}, {profile.Gender}, {profile.CitizenId}, {profile.Address},
                    {profile.Phone}, {profile.Email}, {profile.MaritalStatus}, {department}, {position}, {profile.HireDate},
                    {monthlyBase}, N'Đang làm việc', SYSDATETIME(), SYSDATETIME())
            """).ToListAsync(token);
        return codes.Single();
    }

    public sealed record UpdateFields(bool CitizenId, bool Email, bool Status, decimal? MonthlyBase);

    public async Task UpdateAsync(EmployeeProfile profile, UpdateFields fields, CancellationToken token)
    {
        Validate(profile);
        var (department, position) = await ResolveOrganizationAsync(profile, token);
        var status = profile.Status == "DinhChi" ? "Đình chỉ" : "Đang làm việc";
        // The existing contact-field triggers remain active until other Windows writers are moved.
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE dbo.NhanVien
            SET GioiTinh = {profile.Gender}, TinhTrangHonNhan = {profile.MaritalStatus},
                CCCD = CASE WHEN {fields.CitizenId} = 1 THEN {profile.CitizenId} ELSE CCCD END,
                Email = CASE WHEN {fields.Email} = 1 THEN {profile.Email} ELSE Email END,
                TrangThai = CASE WHEN {fields.Status} = 1 THEN {status} ELSE TrangThai END,
                MucLuong = COALESCE({fields.MonthlyBase}, MucLuong),
                MaPhongBan = {department}, MaChucVu = {position}, NgayVaoLam = {profile.HireDate},
                NgayCapNhat = SYSDATETIME()
            WHERE MaNV = {profile.EmployeeCode}
            """, token);
        if (changed != 1) throw new DomainRuleException("employees.desktop_profile_unlinked", "Hồ sơ chưa liên kết với mã Windows.");
    }

    public async Task OffboardAsync(EmployeeProfile profile, CancellationToken token)
    {
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE dbo.NhanVien
            SET TrangThai=N'Nghỉ việc', NgayNghiViec={profile.TerminationDate}, NgayCapNhat=SYSDATETIME()
            WHERE MaNV={profile.EmployeeCode}
            """, token);
        if (changed != 1) throw new DomainRuleException("employees.desktop_profile_unlinked", "Hồ sơ chưa liên kết với mã Windows.");

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE account SET TrangThai=N'Đã khóa'
            FROM dbo.TaiKhoan account
            JOIN dbo.NhanVien employee ON employee.MaNhanVien=account.MaNhanVien
            WHERE employee.MaNV={profile.EmployeeCode}
            """, token);
    }
}
