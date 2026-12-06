using HRM.Next.Domain.Departments;
using Microsoft.EntityFrameworkCore;

namespace HRM.Next.Infrastructure.Persistence;

// Other WinForms modules still reference dbo.PhongBan by its integer key.
public sealed class DesktopDepartmentProjection(HrmDbContext db)
{
    public bool Enabled => db.Database.IsSqlServer() &&
        db.Database.GetDbConnection().Database.StartsWith("HRM_Desktop_Demo_", StringComparison.OrdinalIgnoreCase);

    private sealed record PositionKey(Guid Id, int DesktopId);

    public async Task<Dictionary<Guid, int?>> PositionKeysAsync(CancellationToken token)
    {
        var rows = await db.Database.SqlQueryRaw<PositionKey>("""
            SELECT currentPosition.Id, legacy.MaChucVu AS DesktopId
            FROM personnel.Positions currentPosition
            JOIN dbo.ChucVu legacy ON currentPosition.Name = LTRIM(RTRIM(legacy.TenChucVu))
            """).ToListAsync(token);
        return rows.GroupBy(row => row.Id).Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => (int?)group.Single().DesktopId);
    }

    public async Task SaveAsync(Department department, CancellationToken token)
    {
        if (!Enabled) return;
        var managerCode = department.ManagerId == null ? null : await db.EmployeeProfiles
            .Where(p => p.Id == department.ManagerId).Select(p => p.EmployeeCode).SingleOrDefaultAsync(token);
        var foundedOn = department.FoundedOn?.ToDateTime(TimeOnly.MinValue);
        var status = department.Status ?? "Hoạt động";
        if (department.DesktopId is int desktopId)
        {
            var updated = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE dbo.PhongBan
                SET TenPhongBan = {department.Name}, MoTaChucNang = {department.Description},
                    DiaDiemLamViec = {department.Location}, TrangThai = {status}, NganSach = {department.Budget},
                    MaTruongPhong = (SELECT MaNhanVien FROM dbo.NhanVien WHERE MaNV = {managerCode}),
                    NgayThanhLap = {foundedOn}, NgayCapNhat = SYSDATETIME()
                WHERE MaPhongBan = {desktopId}
                """, token);
            if (updated != 1) throw new InvalidOperationException("Không tìm thấy phòng ban tương ứng trong dữ liệu Windows.");
            return;
        }

        var rows = await db.Database.SqlQuery<int>($"""
            INSERT dbo.PhongBan (TenPhongBan, MoTaChucNang, DiaDiemLamViec, TrangThai, NganSach, MaTruongPhong,
                                NgayThanhLap, NgayTao, NgayCapNhat)
            OUTPUT inserted.MaPhongBan AS Value
            SELECT {department.Name}, {department.Description}, {department.Location}, {status}, {department.Budget},
                   (SELECT MaNhanVien FROM dbo.NhanVien WHERE MaNV = {managerCode}),
                   {foundedOn}, SYSDATETIME(), SYSDATETIME()
            """).ToListAsync(token);
        department.LinkDesktop(rows.Single());
    }
}
