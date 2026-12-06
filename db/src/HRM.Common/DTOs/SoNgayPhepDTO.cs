namespace HRM.Common.DTOs;

public sealed record NhanVienCapPhepDTO(Guid Id, string MaNhanVien, string HoTen)
{
    public string HoTenVaMa => $"{HoTen} · {MaNhanVien}";
}

public class SoNgayPhepDTO
{
    public int Nam { get; set; }
    public decimal TongSoNgayPhep { get; set; }
    public decimal SoNgayDaSuDung { get; set; }
    public decimal SoNgayConLai { get; set; }
}
