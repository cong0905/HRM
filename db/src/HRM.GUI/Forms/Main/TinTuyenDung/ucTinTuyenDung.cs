using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Main.TinTuyenDung
{
    public partial class ucTinTuyenDung : UserControl
    {
        private readonly ITinTuyenDungService _tinTuyenDungService;
        private readonly UserSessionDTO? _session;

        public ucTinTuyenDung() : this(null) { }

        public ucTinTuyenDung(UserSessionDTO? session)
        {
            InitializeComponent();
            Dock = DockStyle.Fill;
            _session = session;
            if (UIHelper.IsDesignTime())
            {
                _tinTuyenDungService = null!;
                return;
            }
            _tinTuyenDungService = Program.ServiceProvider.GetRequiredService<ITinTuyenDungService>();
            Load += async (_, _) => await LoadTinTuyenDungView();
        }

        private async Task LoadTinTuyenDungView()
        {
            BackColor = HrmTheme.Canvas;
            var lblTitle = UIHelper.CreateModuleTitleLabel("Tin tuyển dụng", new Point(20, 14));
            var txtSearch = new TextBox { Width = 315, Font = new Font("Segoe UI", 10),
                PlaceholderText = "Mã tin hoặc vị trí tuyển dụng", AccessibleName = "Tìm kiếm",
                Margin = new Padding(0, 5, 8, 0) };
            var btnSearch = HrmTheme.RegisterAction("Tìm kiếm", 94);
            var isManager = UIHelper.IsHROrAdmin(_session);
            var btnAdd = HrmTheme.RegisterAction("Thêm tin", 119, primary: true, visible: isManager);
            var btnEdit = HrmTheme.RegisterAction("Chỉnh sửa", 87, visible: isManager);
            var btnDelete = HrmTheme.RegisterAction("Xóa", 61, visible: isManager);
            btnDelete.ForeColor = Color.Firebrick;
            var toolbar = HrmTheme.CreateRegisterToolbar(this, [txtSearch, btnSearch], [btnAdd, btnEdit, btnDelete]);

            var dgv = UIHelper.CreateStyledDataGridView("dgvTinTuyenDung"); // Đổi tên control
            dgv.Location = new Point(20, 153);
            dgv.Size = new Size(Math.Max(0, Width - 40), Math.Max(0, Height - 173));
            dgv.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;

            dgv.DataBindingComplete += (s, e) =>
            {
                foreach (DataGridViewColumn col in dgv.Columns)
                {
                    col.MinimumWidth = 100;
                    switch (col.DataPropertyName)
                    {

                        case "MaHienThi": col.HeaderText = "Mã Tin"; col.MinimumWidth = 80; break;
                        case "ViTriTuyenDung": col.HeaderText = "Vị trí tuyển dụng"; col.MinimumWidth = 200; break;
                        case "SoLuongCanTuyen": col.HeaderText = "Số lượng"; col.MinimumWidth = 80; break;
                        case "MoTaCongViec":
                            col.HeaderText = "Mô tả công Việc";
                            col.Width = 350;
                            col.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                            break;
                        case "TenPhongBan": col.HeaderText = "Phòng ban"; col.MinimumWidth = 150; ; break;
                        case "YeuCauUngVien": col.HeaderText = "Yêu cầu ứng viên"; col.MinimumWidth = 100; col.DefaultCellStyle.WrapMode = DataGridViewTriState.True; break;
                        case "ThoiHanNhanHoSo": col.HeaderText = "Hạn nộp hồ sơ"; col.DefaultCellStyle.Format = "dd/MM/yyyy"; break;
                        case "MucLuong": col.HeaderText = "Mức lương (VNĐ)"; col.MinimumWidth = 150; break;
                        case "TrangThai": col.HeaderText = "Trạng Thái"; break;
                        case "DuongLinkTin":
                            col.HeaderText = "Đường link tin";
                            col.MinimumWidth = 200;
                            col.DefaultCellStyle.ForeColor = Color.Blue;
                            col.DefaultCellStyle.Font = new Font(dgv.Font, FontStyle.Underline);
                            col.DefaultCellStyle.SelectionForeColor = Color.Blue;
                            col.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                            break;
                        case "MaTinTuyenDung": col.Visible = false; break;
                        default: col.Visible = false; break;
                    }
                }

            };

            btnSearch.Click += async (s, e) =>
            {
                try
                {
                    var keyword = txtSearch.Text.Trim();
                    dgv.DataSource = string.IsNullOrWhiteSpace(keyword)
                        ? await _tinTuyenDungService.GetAllAsync()
                        : await _tinTuyenDungService.SearchAsync(keyword);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Lỗi tìm kiếm dữ liệu: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            btnAdd.Click += async (s, e) =>
            {
                try
                {
                    var frm = Program.ServiceProvider.GetRequiredService<Forms.Main.TinTuyenDung.frmThemTinTuyenDung>();
                    if (frm.ShowDialog() == DialogResult.OK)
                    {
                        dgv.DataSource = await _tinTuyenDungService.GetAllAsync();
                    }
                }
                catch (InvalidOperationException)
                {
                    MessageBox.Show("Lỗi: Chưa đăng ký frmThemTinTuyenDung trong file Program.cs!", "Lỗi hệ thống", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Có lỗi xảy ra: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            btnEdit.Click += async (s, e) =>
            {
                if (dgv.CurrentRow != null && dgv.CurrentRow.Index >= 0)
                {
                    try
                    {
                        int idDuocChon = Convert.ToInt32(dgv.CurrentRow.Cells["MaTinTuyenDung"].Value);
                        var frm = Program.ServiceProvider.GetRequiredService<Forms.Main.TinTuyenDung.frmSuaTinTuyenDung>();
                        frm.MaTinCachSua = idDuocChon;

                        if (frm.ShowDialog() == DialogResult.OK)
                        {
                            dgv.DataSource = await _tinTuyenDungService.GetAllAsync();
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Có lỗi khi mở Form Sửa: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                else
                {
                    MessageBox.Show("Vui lòng click chọn một tin tuyển dụng trong danh sách trước khi bấm Sửa!", "Hướng dẫn", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
                }
            };

            btnDelete.Click += async (s, e) =>
            {
                if (dgv.CurrentRow != null && dgv.CurrentRow.Index >= 0)
                {
                    string tenViTri = dgv.CurrentRow.Cells["ViTriTuyenDung"].Value?.ToString() ?? "tin này";
                    int idCachXoa = Convert.ToInt32(dgv.CurrentRow.Cells["MaTinTuyenDung"].Value);

                    var xacNhan = MessageBox.Show(
                        $"Bạn có chắc chắn muốn xóa vĩnh viễn {tenViTri} không?\nHành động này không thể hoàn tác!",
                        "Cảnh báo xóa",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button2);
                    if (xacNhan == DialogResult.Yes)
                    {
                        try
                        {
                            bool isSuccess = await _tinTuyenDungService.DeleteTinTuyenDungAsync(idCachXoa);

                            if (isSuccess)
                            {
                                MessageBox.Show("Đã xóa thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                dgv.DataSource = await _tinTuyenDungService.GetAllAsync();
                            }
                            else
                            {
                                MessageBox.Show("Xóa thất bại! Dữ liệu này có thể đang bị ràng buộc ở nơi khác.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            }
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show($"Lỗi hệ thống khi xóa: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }
                else
                {
                    MessageBox.Show("Vui lòng click chọn một tin tuyển dụng cần xóa!", "Hướng dẫn", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
                }
            };

            dgv.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && dgv.Columns[e.ColumnIndex].DataPropertyName == "DuongLinkTin")
                {
                    var linkCV = dgv.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString();

                    if (!string.IsNullOrEmpty(linkCV) && (linkCV.StartsWith("http://") || linkCV.StartsWith("https://")))
                    {
                        var xacNhan = MessageBox.Show(
                            $"Bạn chuẩn bị mở một liên kết ngoài ứng dụng:\n\n{linkCV}\n\nBạn có muốn tiếp tục mở bằng trình duyệt không?",
                            "Cảnh báo bảo mật",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question,
                            MessageBoxDefaultButton.Button2
                        );

                        if (xacNhan == DialogResult.Yes)
                        {
                            try
                            {
                                var psi = new System.Diagnostics.ProcessStartInfo
                                {
                                    FileName = linkCV,
                                    UseShellExecute = true
                                };
                                System.Diagnostics.Process.Start(psi);
                            }
                            catch (Exception ex)
                            {
                                MessageBox.Show($"Không thể mở link: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            }
                        }
                    }
                    else
                    {
                        MessageBox.Show("Đường dẫn này không hợp lệ hoặc không phải là liên kết web!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            };

            Controls.AddRange([lblTitle, toolbar, dgv]);
            try
            {
                var data = await _tinTuyenDungService.GetAllAsync();
                dgv.DataSource = data;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi tải dữ liệu: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
