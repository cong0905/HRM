using HRM.Common.DTOs;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HRM.BLL.Interfaces;

public interface IDonNghiPhepService
{
    bool SupportsLeaveGrant => false;
    Task<bool> CanReadOwnLeaveAsync() => Task.FromResult(true);
    Task<SoNgayPhepDTO?> GetOwnLeaveBalanceAsync(int year) => throw new NotSupportedException();
    Task<List<NgayLichNghiPhepDTO>> GetLeaveCalendarAsync(int year, int month) => throw new NotSupportedException();
    Task<List<NhanVienCapPhepDTO>> GetNhanVienCapPhepAsync() => throw new NotSupportedException();
    Task<SoNgayPhepDTO?> GetQuyPhepNhanVienAsync(Guid employeeId, int year) => throw new NotSupportedException();
    Task CapQuyPhepAsync(Guid employeeId, int year, decimal days, string reason, string key) => throw new NotSupportedException();
    Task<List<DonNghiPhepDTO>> GetByNhanVienAsync(int maNhanVien);
    Task<List<DonNghiPhepDTO>> GetPendingAsync();
    /// <summary>Toàn bộ đơn (mới nhất trước), lọc theo nhân viên và/hoặc khoảng ngày nghỉ.</summary>
    Task<List<DonNghiPhepDTO>> GetAllTraCuuAsync(string? keyword, DateTime? tuNgay, DateTime? denNgay);
    Task<List<LoaiNghiPhepDTO>> GetLoaiNghiPhepAsync();
    Task<SoNgayPhepDTO> GetSoNgayPhepAsync(int maNhanVien, int nam);
    Task CreateAsync(int maNhanVien, int maLoaiPhep, DateTime ngayBatDau, DateTime ngayKetThuc, string lyDo);
    Task ApproveAsync(int maDonPhep, int nguoiDuyet);
    Task RejectAsync(int maDonPhep, int nguoiDuyet, string lyDoTuChoi);
    Task CancelAsync(int maDonPhep, int maNhanVienChuDon, string lyDoHuy);
    Task ApproveAsync(DonNghiPhepDTO don, int nguoiDuyet) => ApproveAsync(don.MaDonPhep, nguoiDuyet);
    Task ApproveAsync(DonNghiPhepDTO don, int nguoiDuyet, string lyDo) => ApproveAsync(don, nguoiDuyet);
    Task RejectAsync(DonNghiPhepDTO don, int nguoiDuyet, string lyDo) => RejectAsync(don.MaDonPhep, nguoiDuyet, lyDo);
    Task CancelAsync(DonNghiPhepDTO don, int maNhanVien, string lyDo) => CancelAsync(don.MaDonPhep, maNhanVien, lyDo);
}
