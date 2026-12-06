namespace HRM.Common.DTOs;

public sealed record CaLamViecDTO(TimeOnly StartsAt, TimeOnly EndsAt);
public sealed record LichChamCongDTO(DateOnly BusinessDate, DateTimeOffset ServerTimeUtc,
    bool CalendarConfigured, CaLamViecDTO? Shift, bool ApprovedLeave);

public class ChamCongDTO
{
    [System.ComponentModel.Browsable(false)]
    public Guid? ApiEmployeeId { get; set; }
    [System.ComponentModel.Browsable(false)]
    public string? RowVersion { get; set; }
    public int MaChamCong { get; set; }
    public int MaNhanVien { get; set; }
    public string? MaNV { get; set; }
    public string? TenNhanVien { get; set; }
    public string? TenPhongBan { get; set; }
    public string? TenChucVu { get; set; }
    public DateTime NgayChamCong { get; set; }
    public TimeSpan? GioVao { get; set; }
    public TimeSpan? GioRa { get; set; }
    public decimal? TongGioLam { get; set; }
    public string? HinhThuc { get; set; }
    public string TrangThai { get; set; } = string.Empty;
    public string? GhiChu { get; set; }
    /// <summary>Chỉ hiển thị trên UI cho Admin.</summary>
    public string? Hwid { get; set; }
}
