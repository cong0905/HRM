using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Main.NhanVien
{
    public partial class ucNhanVien : UserControl
    {
        private readonly UserSessionDTO? _session;

        private DataGridView? _dgv;
        private TextBox? _txtSearch;
        private ComboBox? _cboPhongBan;
        private ComboBox? _cboTrangThai;
        private ComboBox? _cboGioiTinh;
        private Label? _lblCount;
        private System.Windows.Forms.Timer? _debounceTimer;
        private bool _isLoading; // chặn event khi đang khởi tạo
        private int _filterRevision;
        private bool _useSharedSalary;

        public ucNhanVien() : this(null) { }

        public ucNhanVien(UserSessionDTO? session)
        {
            InitializeComponent();
            Dock = DockStyle.Fill;
            _session = session;
            if (UIHelper.IsDesignTime()) return;
            Load += async (_, _) => await BuildView();
            Disposed += (_, _) => _debounceTimer?.Dispose();
        }

        private async Task BuildView()
        {
            _isLoading = true;
            BackColor = HrmTheme.Canvas;
            var canManage = UIHelper.IsAdmin(_session) || _session?.CanManageEmployees == true;

            // ── Tiêu đề ──────────────────────────────────────────────────────
            Controls.Add(new Label
            {
                Text = "Quản lý nhân viên",
                Font = new Font("Segoe UI", 19, FontStyle.Bold),
                ForeColor = HrmTheme.Navy,
                AutoSize = true,
                Location = new Point(20, 14)
            });

            // ── Thanh tìm kiếm & bộ lọc ──────────────────────────────────────
            var pnlFilter = new Panel
            {
                Location = new Point(20, 55),
                Size = new Size(Math.Max(0, Width - 40), 90),
                BackColor = HrmTheme.Surface,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _txtSearch = new TextBox
            {
                Location = new Point(105, 5),
                Size = new Size(250, 28),
                Font = new Font("Segoe UI", 10),
                AccessibleName = "Tìm nhân viên",
                PlaceholderText = "Tên, mã nhân viên, số điện thoại, email hoặc CCCD"
            };
            _txtSearch.TextChanged += OnFilterChanged;
            _txtSearch.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) e.SuppressKeyPress = true; };

            _cboPhongBan = new ComboBox
            {
                Location = new Point(0, 56),
                AccessibleName = "Lọc theo phòng ban",
                Size = new Size(160, 28),
                Font = new Font("Segoe UI", 9),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat
            };
            _cboPhongBan.SelectedIndexChanged += OnFilterChanged;

            _cboTrangThai = new ComboBox
            {
                Location = new Point(170, 56),
                AccessibleName = "Lọc theo trạng thái",
                Size = new Size(140, 28),
                Font = new Font("Segoe UI", 9),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat
            };
            _cboTrangThai.Items.AddRange(new[] { "Tất cả", "Đang làm việc", "Nghỉ phép", "Nghỉ việc" });
            _cboTrangThai.SelectedIndex = 0;
            _cboTrangThai.SelectedIndexChanged += OnFilterChanged;

            _cboGioiTinh = new ComboBox
            {
                Location = new Point(320, 56),
                AccessibleName = "Lọc theo giới tính",
                Size = new Size(110, 28),
                Font = new Font("Segoe UI", 9),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat
            };
            _cboGioiTinh.Items.AddRange(new[] { "Tất cả", "Nam", "Nữ", "Khác" });
            _cboGioiTinh.SelectedIndex = 0;
            _cboGioiTinh.SelectedIndexChanged += OnFilterChanged;

            var btnReset = new Button { Text = "Xóa bộ lọc", Location = new Point(440, 51), Size = new Size(99, 32) };
            HrmTheme.StyleButton(btnReset);
            btnReset.Click += async (_, _) =>
            {
                _isLoading = true;
                _txtSearch.Clear();
                if (_cboPhongBan.Items.Count > 0) _cboPhongBan.SelectedIndex = 0;
                _cboTrangThai.SelectedIndex = 0;
                _cboGioiTinh.SelectedIndex = 0;
                _isLoading = false;
                await ApplyFilter();
            };

            _lblCount = new Label
            {
                Location = new Point(275, 5),
                Size = new Size(125, 26),
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 9),
                ForeColor = HrmTheme.Muted
            };

            pnlFilter.Controls.AddRange(new Control[]
            {
                UIHelper.CreateFilterLabel("Tìm nhân viên", new Point(0, 10)), _txtSearch,
                UIHelper.CreateFilterLabel("Phòng ban", new Point(0, 36)), _cboPhongBan,
                UIHelper.CreateFilterLabel("Trạng thái", new Point(170, 36)), _cboTrangThai,
                UIHelper.CreateFilterLabel("Giới tính", new Point(320, 36)), _cboGioiTinh, btnReset, _lblCount
            });
            void LayoutSearch()
            {
                _lblCount.Left = Math.Max(200, pnlFilter.ClientSize.Width - _lblCount.Width);
                _txtSearch.Width = Math.Max(150, _lblCount.Left - _txtSearch.Left - 10);
            }
            pnlFilter.SizeChanged += (_, _) => LayoutSearch();
            LayoutSearch();
            Controls.Add(pnlFilter);

            // ── Nút hành động ─────────────────────────────────────────────────
            var pnlActions = new Panel
            {
                Location = new Point(20, 150),
                Size = new Size(Width - 40, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            if (canManage)
            {
                var btnAdd = new Button { Text = "Thêm nhân viên", Location = new Point(0, 2), Size = new Size(128, 32) };
                HrmTheme.StyleButton(btnAdd, primary: true);
                btnAdd.Click += async (_, _) =>
                {
                    var frm = Program.ServiceProvider.GetRequiredService<frmThemNhanVien>();
                    if (frm.ShowDialog() == DialogResult.OK)
                        await ApplyFilter();
                };

                var btnEdit = new Button { Text = "Chỉnh sửa", Location = new Point(138, 2), Size = new Size(96, 32) };
                HrmTheme.StyleButton(btnEdit);
                btnEdit.Click += async (_, _) =>
                {
                    if (_dgv == null || _dgv.SelectedRows.Count == 0 || _dgv.SelectedRows[0].DataBoundItem is not NhanVienDTO dto)
                    {
                        MessageBox.Show("Vui lòng chọn nhân viên cần sửa!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    using var scope = Program.ServiceProvider.CreateScope();
                    var nhanVienSvc = scope.ServiceProvider.GetRequiredService<INhanVienService>();
                    var phongBanSvc = scope.ServiceProvider.GetRequiredService<IPhongBanService>();
                    var chucVuRepo = scope.ServiceProvider.GetRequiredService<HRM.DAL.Repositories.IRepository<HRM.Domain.Entities.ChucVu>>();
                    var frm = new frmSuaNhanVien(nhanVienSvc, phongBanSvc, chucVuRepo, dto);
                    if (frm.ShowDialog() == DialogResult.OK)
                        await ApplyFilter();
                };

                var btnDelete = new Button { Text = "Xóa", Location = new Point(244, 2), Size = new Size(84, 32) };
                HrmTheme.StyleButton(btnDelete);
                btnDelete.ForeColor = Color.Firebrick;
                btnDelete.Click += async (_, _) =>
                {
                    if (_dgv == null || _dgv.SelectedRows.Count == 0 || _dgv.SelectedRows[0].DataBoundItem is not NhanVienDTO dto)
                    {
                        MessageBox.Show("Vui lòng chọn nhân viên cần xóa!", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (MessageBox.Show($"Xóa nhân viên [{dto.HoTen}]?", "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                        return;
                    try
                    {
                        using var scope = Program.ServiceProvider.CreateScope();
                        var svc = scope.ServiceProvider.GetRequiredService<INhanVienService>();
                        await svc.DeleteAsync(dto.MaNhanVien);
                        MessageBox.Show("Xóa thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        await ApplyFilter();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Lỗi: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                pnlActions.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnDelete });
            }

            Controls.Add(pnlActions);

            // ── DataGridView ───────────────────────────────────────────────────
            _dgv = UIHelper.CreateStyledDataGridView("dgvNhanVien");
            _useSharedSalary = Program.ServiceProvider.GetRequiredService<INhanVienService>() is ApiEmployeeService;
            var gridTop = canManage ? 196 : 150;
            _dgv.Location = new Point(20, gridTop);
            _dgv.Size = new Size(Math.Max(0, Width - 40), Math.Max(0, Height - gridTop - 20));
            _dgv.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _dgv.DataBindingComplete += ApplyColumnHeaders;
            _dgv.CellFormatting += (_, e) =>
            {
                if (e.RowIndex < 0 || e.CellStyle is null) return;
                var property = _dgv.Columns[e.ColumnIndex].DataPropertyName;
                if (_useSharedSalary && property == nameof(NhanVienDTO.MucLuong) &&
                    _dgv.Rows[e.RowIndex].DataBoundItem is NhanVienDTO employee)
                {
                    e.Value = employee.MucLuongHieuLuc?.ToString("#,0.##", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")) ?? "—";
                    e.FormattingApplied = true;
                    return;
                }
                if (property != nameof(NhanVienDTO.TrangThai)) return;
                var status = e.Value as string;
                e.CellStyle.ForeColor = status switch
                {
                    "Đang làm việc" => Color.FromArgb(6, 95, 70),
                    "Đình chỉ" or "Nghỉ phép" => Color.FromArgb(146, 64, 14),
                    "Đã nghỉ việc" or "Nghỉ việc" => Color.FromArgb(153, 27, 27),
                    _ => HrmTheme.Muted
                };
                e.CellStyle.BackColor = status switch
                {
                    "Đang làm việc" => Color.FromArgb(236, 253, 245),
                    "Đình chỉ" or "Nghỉ phép" => Color.FromArgb(255, 251, 235),
                    "Đã nghỉ việc" or "Nghỉ việc" => Color.FromArgb(254, 242, 242),
                    _ => HrmTheme.Tint
                };
            };
            Controls.Add(_dgv);
            _debounceTimer = new System.Windows.Forms.Timer { Interval = 400 };
            _debounceTimer.Tick += async (_, _) =>
            {
                _debounceTimer.Stop();
                await ApplyFilter();
            };

            await LoadComboBoxData();
            _isLoading = false;
            await ApplyFilter();
        }

        private async Task LoadComboBoxData()
        {
            try
            {
                using var scope = Program.ServiceProvider.CreateScope();
                var phongBanSvc = scope.ServiceProvider.GetRequiredService<IPhongBanService>();
                var phongBans = await phongBanSvc.GetAllAsync();
                if (IsDisposed || Disposing) return;

                _cboPhongBan!.Items.Clear();
                _cboPhongBan.Items.Add("Tất cả phòng ban");
                foreach (var pb in phongBans)
                    _cboPhongBan.Items.Add(pb);
                _cboPhongBan.DisplayMember = "TenPhongBan";
                _cboPhongBan.SelectedIndex = 0;
            }
            catch { }
        }

        private void OnFilterChanged(object? sender, EventArgs e)
        {
            if (_isLoading) return; // Không tìm kiếm khi đang khởi tạo giao diện
            _filterRevision++;

            if (sender is TextBox)
            {
                _debounceTimer?.Stop();
                _debounceTimer?.Start();
            }
            else
            {
                _debounceTimer?.Stop();
                _ = ApplyFilter();
            }
        }

        private async Task ApplyFilter()
        {
            if (IsDisposed || Disposing) return;
            var revision = ++_filterRevision;
            try
            {
                var keyword = _txtSearch?.Text.Trim();

                int? maPhongBan = null;
                if (_cboPhongBan?.SelectedItem is PhongBanDTO pb)
                    maPhongBan = pb.MaPhongBan;

                var trangThai = _cboTrangThai?.SelectedItem?.ToString();
                var gioiTinh = _cboGioiTinh?.SelectedItem?.ToString();

                // Tạo scope riêng → DbContext riêng → không bao giờ xung đột
                using var scope = Program.ServiceProvider.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<INhanVienService>();
                var data = await svc.FilterAsync(keyword, maPhongBan, trangThai, gioiTinh);
                if (IsDisposed || Disposing || revision != _filterRevision) return;

                if (_dgv != null)
                    _dgv.DataSource = data;

                if (_lblCount != null)
                    _lblCount.Text = $"{data.Count:N0} hồ sơ";
            }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing || revision != _filterRevision) return;
                MessageBox.Show($"Lỗi tìm kiếm: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ApplyColumnHeaders(object? sender, DataGridViewBindingCompleteEventArgs e)
        {
            if (_dgv == null) return;
            foreach (DataGridViewColumn col in _dgv.Columns)
            {
                col.MinimumWidth = 90;
                switch (col.DataPropertyName)
                {
                    case "MaNV": ConfigureOverviewColumn(col, "Mã NV", 0, 102); break;
                    case "HoTen": ConfigureOverviewColumn(col, "Họ và tên", 1, 144); break;
                    case "TenPhongBan": ConfigureOverviewColumn(col, "Phòng ban", 2, 169); break;
                    case "TenChucVu": ConfigureOverviewColumn(col, "Chức vụ", 3, 96); break;
                    case "TrangThai": ConfigureOverviewColumn(col, "Trạng thái", 4, 116); break;
                    case "MucLuong":
                        col.HeaderText = _useSharedSalary ? "Lương hiện tại (đ)" : "Mức lương";
                        col.Visible = !_useSharedSalary || _session?.CanReadTeamPayroll == true || UIHelper.IsAdmin(_session);
                        if (_useSharedSalary) col.SortMode = DataGridViewColumnSortMode.NotSortable;
                        col.DefaultCellStyle.Format = "N0";
                        col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                        col.DisplayIndex = 5;
                        break;
                    case "SoDienThoai": col.HeaderText = "SĐT"; break;
                    case "Email": col.HeaderText = "Email"; col.MinimumWidth = 150; break;
                    case "NgaySinh": col.HeaderText = "Ngày Sinh"; col.DefaultCellStyle.Format = "dd/MM/yyyy"; break;
                    case "GioiTinh": col.HeaderText = "Giới Tính"; break;
                    case "NgayVaoLam": col.HeaderText = "Ngày Vào Làm"; col.DefaultCellStyle.Format = "dd/MM/yyyy"; break;
                    case "CCCD": col.HeaderText = "CCCD"; break;
                    case "DiaChi": col.HeaderText = "Địa Chỉ"; col.MinimumWidth = 160; break;
                    case "TinhTrangHonNhan": col.HeaderText = "Hôn Nhân"; break;
                    case "MaNhanVien":
                    case "MaPhongBan":
                    case "MaChucVu":
                    case "AnhDaiDien":
                        col.Visible = false;
                        break;
                }
            }
        }

        private static void ConfigureOverviewColumn(DataGridViewColumn column, string title, int index, int width)
        {
            column.HeaderText = title;
            column.DisplayIndex = index;
            column.MinimumWidth = 70;
            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            column.Width = width;
        }
    }
}
