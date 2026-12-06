using HRM.GUI.Integration;
using System;
using System.Globalization;
using System.Windows.Forms;
using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.DAL.Repositories;
using HRM.Domain.Entities;

namespace HRM.GUI.Forms.Main
{
    public partial class frmSuaNhanVien : Form
    {
        private readonly INhanVienService _nhanVienService;
        private readonly IPhongBanService _phongBanService;
        private readonly IRepository<ChucVu> _chucVuRepo;
        private readonly int _maNV;
        private NhanVienDTO _nhanVien;
        private readonly TextBox _address = new() { Name = "txtDiaChi", MaxLength = 256, AccessibleName = "Địa chỉ" };

        public frmSuaNhanVien(INhanVienService nhanVienService, IPhongBanService phongBanService, IRepository<ChucVu> chucVuRepo, NhanVienDTO nhanVien)
        {
            _nhanVienService = nhanVienService;
            _phongBanService = phongBanService;
            _chucVuRepo = chucVuRepo;
            _maNV = nhanVien.MaNhanVien;
            _nhanVien = nhanVien;
            InitializeComponent();
            if (_nhanVienService is ApiEmployeeService)
            {
                cboTrangThai.Items.Remove("Đã nghỉ việc");
                txtMucLuong.ReadOnly = true;
                txtMucLuong.AccessibleName = "Lương hiện tại. Đổi mức lương ở mục Bảng lương.";
                txtMucLuong.Width = 143;
                Controls.Add(new Label { Text = "Đổi ở mục Lương", AutoSize = true, ForeColor = System.Drawing.SystemColors.GrayText,
                    Location = new Point(txtMucLuong.Right + 8, txtMucLuong.Top + 4) });
                var y = btnLuu.Top;
                var label = new Label { Text = "Địa chỉ:", AutoSize = true, Location = new Point(30, y + 3) };
                _address.SetBounds(txtEmail.Left, y, txtEmail.Width, txtEmail.Height);
                Controls.Add(label);
                Controls.Add(_address);
                btnLuu.Top += 40;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + 40);
            }
            btnLuu.Enabled = false;
            LoadData();
        }

        private async void LoadData()
        {
            try
            {
                if (_nhanVienService is ApiEmployeeService)
                    _nhanVien = await _nhanVienService.GetByIdAsync(_maNV) ?? throw new InvalidOperationException("Không tìm thấy hồ sơ.");
                // Load Phòng ban
                var phongBans = await _phongBanService.GetAllAsync();
                cboPhongBan.DataSource = phongBans;
                cboPhongBan.DisplayMember = "TenPhongBan";
                cboPhongBan.ValueMember = "MaPhongBan";

                // Load Chức vụ
                var chucVus = await _chucVuRepo.GetAllAsync();
                cboChucVu.DataSource = chucVus;
                cboChucVu.DisplayMember = "TenChucVu";
                cboChucVu.ValueMember = "MaChucVu";

                // Đổ dữ liệu cũ
                txtHoTen.Text = _nhanVien.HoTen;
                dtpNgaySinh.Value = _nhanVien.NgaySinh < dtpNgaySinh.MinDate ? dtpNgaySinh.MinDate : _nhanVien.NgaySinh;
                cboGioiTinh.Text = _nhanVien.GioiTinh;
                txtCCCD.Text = _nhanVien.CCCD;
                txtSoDienThoai.Text = _nhanVien.SoDienThoai;
                txtEmail.Text = _nhanVien.Email;
                txtMucLuong.Text = _nhanVienService is ApiEmployeeService
                    ? _nhanVien.MucLuongHieuLuc?.ToString("#,0.##", CultureInfo.GetCultureInfo("vi-VN")) ?? "—"
                    : _nhanVien.MucLuong.ToString("0.##");
                _address.Text = _nhanVien.DiaChi;
                if (!string.IsNullOrEmpty(_nhanVien.TrangThai) && !cboTrangThai.Items.Contains(_nhanVien.TrangThai))
                    cboTrangThai.Items.Add(_nhanVien.TrangThai);
                dtpNgayVaoLam.Value = _nhanVien.NgayVaoLam < dtpNgayVaoLam.MinDate ? dtpNgayVaoLam.MinDate : _nhanVien.NgayVaoLam;
                cboTrangThai.Text = _nhanVien.TrangThai;

                // Chọn phòng ban hiện tại
                if (_nhanVien.MaPhongBan.HasValue)
                    cboPhongBan.SelectedValue = _nhanVien.MaPhongBan.Value;
                else
                    cboPhongBan.SelectedIndex = -1;

                // Chọn chức vụ hiện tại
                if (_nhanVien.MaChucVu.HasValue)
                    cboChucVu.SelectedValue = _nhanVien.MaChucVu.Value;
                else
                    cboChucVu.SelectedIndex = -1;
                btnLuu.Enabled = _nhanVienService is not ApiEmployeeService || _nhanVien.TrangThai is not ("Nghỉ việc" or "Đã nghỉ việc");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi tải dữ liệu: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async void btnLuu_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtHoTen.Text))
            {
                MessageBox.Show("Vui lòng nhập họ tên!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var salary = _nhanVien.MucLuong;
            if (_nhanVienService is not ApiEmployeeService &&
                (!decimal.TryParse(txtMucLuong.Text.Trim(), out salary) || salary < 0 || salary != decimal.Round(salary, 2)))
            {
                MessageBox.Show("Nhập mức lương không âm, tối đa hai chữ số thập phân.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                btnLuu.Enabled = false;

                var dto = new NhanVienCreateDTO
                {
                    HoTen = txtHoTen.Text.Trim(),
                    RowVersion = _nhanVien.RowVersion,
                    DiaChi = _nhanVienService is ApiEmployeeService ? _address.Text.Trim() : _nhanVien.DiaChi,
                    TinhTrangHonNhan = _nhanVien.TinhTrangHonNhan,
                    NgaySinh = dtpNgaySinh.Value,
                    GioiTinh = cboGioiTinh.Text,
                    SoDienThoai = txtSoDienThoai.Text.Trim(),
                    Email = txtEmail.Text.Trim(),
                    CCCD = txtCCCD.Text.Trim(),
                    MaPhongBan = cboPhongBan.SelectedValue as int?,
                    MaChucVu = cboChucVu.SelectedValue as int?,
                    MucLuong = salary,
                    NgayVaoLam = dtpNgayVaoLam.Value,
                    TrangThai = string.IsNullOrEmpty(cboTrangThai.Text) ? "Đang làm việc" : cboTrangThai.Text
                };

                await _nhanVienService.UpdateAsync(_maNV, dto);
                MessageBox.Show("Cập nhật thông tin thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                var error = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                MessageBox.Show($"Lỗi: {error}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnLuu.Enabled = true;
            }
        }

        private void frmSuaNhanVien_Load(object sender, EventArgs e)
        {

        }
    }
}
