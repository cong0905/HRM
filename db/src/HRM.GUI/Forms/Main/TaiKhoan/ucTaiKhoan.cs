using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Main.TaiKhoan
{
    public partial class ucTaiKhoan : UserControl
    {
        private readonly ITaiKhoanService _taiKhoanService;
        private readonly UserSessionDTO? _session;
        private System.Windows.Forms.Timer? _searchTimer;

        public ucTaiKhoan() : this(null) { }

        public ucTaiKhoan(UserSessionDTO? session)
        {
            InitializeComponent();
            Dock = DockStyle.Fill;
            _session = session;
            if (UIHelper.IsDesignTime())
            {
                _taiKhoanService = null!;
                return;
            }
            _taiKhoanService = Program.ServiceProvider.GetRequiredService<ITaiKhoanService>();
            Load += async (_, _) => await LoadView();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _searchTimer?.Stop();
                _searchTimer?.Dispose();
            }
            base.Dispose(disposing);
        }

        private async Task LoadView()
        {
            BackColor = HrmTheme.Canvas;
            var lblTitle = UIHelper.CreateModuleTitleLabel("Quản lý tài khoản", new Point(20, 14));
            var toolbar = new Panel { Location = new Point(20, 54), Size = new Size(Math.Max(0, Width - 40), 99),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, BackColor = HrmTheme.Surface };
            Label FilterLabel(string text, int left, int top) => new() { Text = text, AutoSize = true,
                Location = new Point(left, top), ForeColor = HrmTheme.Muted };
            var txtSearch = new TextBox { Location = new Point(12, 29), Width = 220,
                Font = new Font("Segoe UI", 10), AccessibleName = "Tìm tài khoản", PlaceholderText = "Tên đăng nhập hoặc chủ tài khoản" };

            var cboVaiTro = new ComboBox { Location = new Point(244, 29), Width = 131,
                AccessibleName = "Vai trò", DropDownStyle = ComboBoxStyle.DropDownList };
            cboVaiTro.Items.AddRange(new[] { "--- Tất cả ---", "Admin", "Quản trị viên", "Quản lý", "Nhân viên" });
            cboVaiTro.SelectedIndex = 0;

            var cboTrangThai = new ComboBox { Location = new Point(387, 29), Width = 130,
                AccessibleName = "Trạng thái", DropDownStyle = ComboBoxStyle.DropDownList };
            cboTrangThai.Items.AddRange(new[] { "--- Tất cả ---", "Hoạt động", "Đã khóa" });
            cboTrangThai.SelectedIndex = 0;

            var btnReset = new Button { Text = "Xóa bộ lọc", Bounds = new Rectangle(529, 23, 98, 32) };
            var btnAdd = new Button { Text = "Thêm tài khoản", Bounds = new Rectangle(12, 61, 119, 32) };
            var btnEdit = new Button { Text = "Chỉnh sửa", Bounds = new Rectangle(141, 61, 89, 32) };
            var btnDelete = new Button { Text = "Xóa", Bounds = new Rectangle(240, 61, 65, 32) };
            HrmTheme.StyleButton(btnReset);
            HrmTheme.StyleButton(btnAdd, primary: true);
            HrmTheme.StyleButton(btnEdit);
            HrmTheme.StyleButton(btnDelete);
            btnDelete.ForeColor = Color.Firebrick;
            toolbar.Controls.AddRange([FilterLabel("Tìm tài khoản", 12, 8), txtSearch, FilterLabel("Vai trò", 244, 8),
                cboVaiTro, FilterLabel("Trạng thái", 387, 8), cboTrangThai, btnReset, btnAdd, btnEdit, btnDelete]);

            var dgv = UIHelper.CreateStyledDataGridView("dgvTaiKhoan");
            dgv.Location = new Point(20, 167);
            dgv.Size = new Size(Math.Max(0, Width - 40), Math.Max(0, Height - 187));

            dgv.DataBindingComplete += (_, _) =>
            {
                foreach (DataGridViewColumn col in dgv.Columns)
                {
                    col.MinimumWidth = 100;
                    switch (col.DataPropertyName)
                    {
                        case "TenDangNhap": col.HeaderText = "Tên Đăng Nhập"; col.MinimumWidth = 150; break;
                        case "TenNhanVien": col.HeaderText = "Chủ Sở Hữu"; col.MinimumWidth = 180; break;
                        case "VaiTro": col.HeaderText = "Vai Trò"; break;
                        case "TrangThai": col.HeaderText = "Trạng Thái"; break;
                        case "NgayTao": col.HeaderText = "Ngày Tạo"; col.DefaultCellStyle.Format = "dd/MM/yyyy HH:mm"; break;
                        case "LanDangNhapCuoi": col.HeaderText = "Đăng Nhập Cuối"; col.DefaultCellStyle.Format = "dd/MM/yyyy HH:mm"; break;
                        case "MaTaiKhoan":
                        case "MaNhanVien":
                            col.Visible = false;
                            break;
                    }
                }
            };

            _searchTimer = new System.Windows.Forms.Timer { Interval = 300 };
            _searchTimer.Tick += async (_, _) =>
            {
                _searchTimer.Stop();
                var kw = txtSearch.Text.Trim();
                var role = cboVaiTro.SelectedItem?.ToString();
                var status = cboTrangThai.SelectedItem?.ToString();
                dgv.DataSource = await _taiKhoanService.SearchAsync(kw, role, status);
            };

            void TriggerSearch()
            {
                _searchTimer.Stop();
                _searchTimer.Start();
            }

            txtSearch.TextChanged += (_, _) => TriggerSearch();
            cboVaiTro.SelectedIndexChanged += (_, _) => TriggerSearch();
            cboTrangThai.SelectedIndexChanged += (_, _) => TriggerSearch();

            btnReset.Click += async (_, _) =>
            {
                txtSearch.Text = string.Empty;
                cboVaiTro.SelectedIndex = 0;
                cboTrangThai.SelectedIndex = 0;
                dgv.DataSource = await _taiKhoanService.GetAllAsync();
            };

            btnAdd.Click += async (_, _) =>
            {
                var frm = Program.ServiceProvider.GetRequiredService<Forms.Auth.frmTaoTaiKhoan>();
                frm.ShowDialog();
                dgv.DataSource = await _taiKhoanService.GetAllAsync();
            };

            btnEdit.Click += async (_, _) =>
            {
                if (dgv.SelectedRows.Count == 0 || dgv.SelectedRows[0].DataBoundItem is not TaiKhoanDTO dto)
                {
                    MessageBox.Show("Vui lòng chọn tài khoản cần sửa!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var frm = new Forms.Auth.frmSuaTaiKhoan(_taiKhoanService, dto);
                if (frm.ShowDialog() == DialogResult.OK)
                {
                    dgv.DataSource = await _taiKhoanService.GetAllAsync();
                }
            };

            btnDelete.Click += async (_, _) =>
            {
                if (dgv.SelectedRows.Count == 0 || dgv.SelectedRows[0].DataBoundItem is not TaiKhoanDTO dto)
                {
                    MessageBox.Show("Vui lòng chọn tài khoản cần xóa!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (_session != null && _session.MaNhanVien == dto.MaNhanVien)
                {
                    MessageBox.Show("Bạn không thể tự xóa tài khoản đang đăng nhập của chính mình!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (MessageBox.Show($"Xóa tài khoản [{dto.TenDangNhap}]?", "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;

                try
                {
                    await _taiKhoanService.DeleteAsync(dto.MaTaiKhoan);
                    dgv.DataSource = await _taiKhoanService.GetAllAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            Controls.Add(lblTitle);
            Controls.Add(toolbar);
            Controls.Add(dgv);

            try
            {
                dgv.DataSource = await _taiKhoanService.GetAllAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi: {ex.Message}");
            }
        }
    }
}
