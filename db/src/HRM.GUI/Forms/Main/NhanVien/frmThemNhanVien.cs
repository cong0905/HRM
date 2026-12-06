using HRM.GUI.Integration;
using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.DAL.Repositories;
using HRM.Domain.Entities;
using HRM.GUI.Helpers;

namespace HRM.GUI.Forms.Main
{
    public partial class frmThemNhanVien : Form
    {
        private readonly INhanVienService _nhanVienService;
        private readonly IPhongBanService _phongBanService;
        private readonly IRepository<ChucVu> _chucVuRepo;
        private readonly TextBox _address = new() { MaxLength = 256, Name = "txtDiaChi" };

        public frmThemNhanVien(INhanVienService nhanVienService, IPhongBanService phongBanService, IRepository<ChucVu> chucVuRepo)
        {
            _nhanVienService = nhanVienService;
            _phongBanService = phongBanService;
            _chucVuRepo = chucVuRepo;
            InitializeComponent();
            if (_nhanVienService is ApiEmployeeService)
            {
                var addressLabel = new Label { Text = "Địa chỉ:", AutoSize = true, Location = new Point(30, 480) };
                _address.SetBounds(120, 477, 260, txtEmail.Height);
                _address.AccessibleName = "Địa chỉ";
                Controls.Add(addressLabel);
                Controls.Add(_address);
                btnLuu.Top += 40;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + 40);
                RequiredFieldHelper.MarkRequired(addressLabel, lblCCCD, lblDienThoai, lblEmail);
            }
            // Trường bắt buộc: Họ tên, Phòng ban, Chức vụ
            RequiredFieldHelper.MarkRequired(lblHoTen, lblPhongBan, lblChucVu);
        }

        private async Task LoadComboBoxData()
        {
            try
            {
                // Load Phòng ban
                var phongBans = await _phongBanService.GetAllAsync();
                cboPhongBan.DataSource = phongBans;
                cboPhongBan.DisplayMember = "TenPhongBan";
                cboPhongBan.ValueMember = "MaPhongBan";
                cboPhongBan.SelectedIndex = -1;

                // Load Chức vụ
                var chucVus = await _chucVuRepo.GetAllAsync();
                cboChucVu.DataSource = chucVus;
                cboChucVu.DisplayMember = "TenChucVu";
                cboChucVu.ValueMember = "MaChucVu";
                cboChucVu.SelectedIndex = -1;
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

            if (_nhanVienService is ApiEmployeeService && new[] { _address.Text, txtCCCD.Text, txtSoDienThoai.Text, txtEmail.Text, cboGioiTinh.Text }.Any(string.IsNullOrWhiteSpace))
            {
                MessageBox.Show("Vui lòng nhập CCCD, email, số điện thoại, giới tính và địa chỉ.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                btnLuu.Enabled = false;

                var dto = new NhanVienCreateDTO
                {
                    HoTen = txtHoTen.Text.Trim(),
                    NgaySinh = dtpNgaySinh.Value,
                    GioiTinh = cboGioiTinh.Text,
                    SoDienThoai = txtSoDienThoai.Text.Trim(),
                    Email = txtEmail.Text.Trim(),
                    CCCD = txtCCCD.Text.Trim(),
                    DiaChi = _address.Text.Trim(),
                    MaPhongBan = cboPhongBan.SelectedValue as int?,
                    MaChucVu = cboChucVu.SelectedValue as int?,
                    MucLuong = decimal.TryParse(txtMucLuong.Text.Trim(), out var luong) ? luong : 0,
                    NgayVaoLam = dtpNgayVaoLam.Value,
                    TrangThai = "Đang làm việc"
                };

                var nhanVienMoi = _nhanVienService is ApiEmployeeService shared
                    ? await shared.CreateAsync(dto, CandidateOrigin)
                    : await _nhanVienService.CreateAsync(dto);

                if (_nhanVienService is ApiEmployeeService)
                {
                    MessageBox.Show($"Đã tạo hồ sơ {nhanVienMoi.MaNV}. Tài khoản đang chờ kích hoạt qua HRM.",
                        "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    var tenDangNhap = !string.IsNullOrWhiteSpace(dto.Email)
                        ? dto.Email.Trim().ToLower()
                        : dto.HoTen.Trim().ToLower();
                    var matKhauMacDinh = dto.NgaySinh.ToString("dd/MM/yyyy");

                    MessageBox.Show(
                        $"Thêm nhân viên thành công!\n\n" +
                        $"Tài khoản đã được tạo tự động.\n" +
                        $"Tên đăng nhập: {tenDangNhap}\n" +
                        $"Mật khẩu: {matKhauMacDinh}\n\n" +
                        $"Vui lòng thông báo nhân viên đổi mật khẩu sau khi đăng nhập lần đầu.",
                        "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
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

        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public HRM.Domain.Entities.UngVien? UngVienTruocDo { get; set; }
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal (Guid Id, string Version)? CandidateOrigin { get; set; }

        private async void frmThemNhanVien_Load(object sender, EventArgs e)
        {
            await LoadComboBoxData();

            if (UngVienTruocDo != null)
            {
                txtHoTen.Text = UngVienTruocDo.HoTen;
                txtEmail.Text = UngVienTruocDo.Email;
                txtSoDienThoai.Text = UngVienTruocDo.SoDienThoai;

                if (UngVienTruocDo.TinTuyenDung != null && UngVienTruocDo.TinTuyenDung.MaPhongBan.HasValue)
                {
                    cboPhongBan.SelectedValue = UngVienTruocDo.TinTuyenDung.MaPhongBan.Value;
                }
            }
        }

        private void txtHoTen_TextChanged(object sender, EventArgs e)
        {

        }

        private void cboChucVu_SelectedIndexChanged(object sender, EventArgs e)
        {

        }
    }
}
