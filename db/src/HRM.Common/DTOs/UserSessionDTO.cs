namespace HRM.Common.DTOs;

public class UserSessionDTO
{
    public int MaNhanVien { get; set; }
    public string HoTen { get; set; } = string.Empty;
    public string VaiTro { get; set; } = string.Empty;
    public string? TenPhongBan { get; set; }
    public int MaTaiKhoan { get; set; }
    public bool CanManageAccounts { get; set; }
    public bool CanReadDepartments { get; set; }
    public bool CanManageDepartments { get; set; }
    public bool CanReadEmployees { get; set; }
    public bool CanManageEmployees { get; set; }
    public bool CanReadOwnPayroll { get; set; }
    public bool CanReadCalendar { get; set; }
    public bool CanManageCalendar { get; set; }
    public bool CanReadOwnPerformance { get; set; }
    public bool CanManagePerformance { get; set; }
    public bool CanManageRecruitment { get; set; }
    public bool CanReadOwnLeave { get; set; }
    public bool CanReadTeamLeave { get; set; }
    public bool CanApproveLeave { get; set; }
    public bool CanCreateOwnLeave { get; set; }
    public bool CanCancelOwnLeave { get; set; }
    public bool CanReadTeamPayroll { get; set; }
    public bool CanReadOwnAttendance { get; set; }
    public bool CanReadTeamAttendance { get; set; }
    public bool CanManageAttendance { get; set; }
    public bool CanManageAttendanceNetworks { get; set; }
}
