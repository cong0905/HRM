using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Main.PhongBan
{
    public partial class ucPhongBan : UserControl
    {
        private readonly IPhongBanService _phongBanService;
        private readonly UserSessionDTO? _session;

        public ucPhongBan() : this(null) { }

        public ucPhongBan(UserSessionDTO? session)
        {
            InitializeComponent();
            Dock = DockStyle.Fill;
            _session = session;
            if (UIHelper.IsDesignTime())
            {
                _phongBanService = null!;
                return;
            }
            _phongBanService = Program.ServiceProvider.GetRequiredService<IPhongBanService>();
            Load += async (_, _) => await LoadView();
        }

        private async Task LoadView()
        {
            BackColor = HrmTheme.Canvas;
            var lblTitle = UIHelper.CreateModuleTitleLabel("Quản lý phòng ban", new Point(20, 14));
            var searchLabel = new Label { Text = "Tìm phòng ban", AutoSize = true, ForeColor = HrmTheme.Muted,
                Location = new Point(12, 19) };
            var txtSearch = new TextBox { Location = new Point(111, 15), Width = 173,
                Font = new Font("Segoe UI", 10), AccessibleName = "Tìm phòng ban", PlaceholderText = "Tên, mô tả hoặc địa điểm" };

            var canManage = UIHelper.IsAdmin(_session) || _session?.CanManageDepartments == true;
            var btnSearch = new Button { Text = "Tìm", Bounds = new Rectangle(296, 11, 56, 33) };
            var btnAdd = new Button { Text = "Thêm phòng ban", Bounds = new Rectangle(361, 11, 116, 33), Visible = canManage };
            var btnEdit = new Button { Text = "Chỉnh sửa", Bounds = new Rectangle(486, 11, 80, 33), Visible = canManage };
            var btnDelete = new Button { Text = "Xóa", Bounds = new Rectangle(574, 11, 50, 33), Visible = canManage };
            HrmTheme.StyleButton(btnSearch);
            HrmTheme.StyleButton(btnAdd, primary: true);
            HrmTheme.StyleButton(btnEdit);
            HrmTheme.StyleButton(btnDelete);
            btnDelete.ForeColor = Color.Firebrick;

            var toolbar = new Panel { Location = new Point(20, 54), Size = new Size(Math.Max(0, Width - 40), 54),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, BackColor = HrmTheme.Surface };
            toolbar.Controls.AddRange([searchLabel, txtSearch, btnSearch, btnAdd, btnEdit, btnDelete]);

            var dgv = UIHelper.CreateStyledDataGridView("dgvPhongBan");
            dgv.Location = new Point(20, 122);
            dgv.Size = new Size(Math.Max(0, Width - 40), Math.Max(0, Height - 142));

            dgv.DataBindingComplete += (_, _) =>
            {
                foreach (DataGridViewColumn col in dgv.Columns)
                {
                    col.MinimumWidth = 100;
                    switch (col.DataPropertyName)
                    {
                        case "MaPhongBan": col.HeaderText = "Mã PB"; col.Visible = false; break;
                        case "TenPhongBan": col.HeaderText = "Tên Phòng Ban"; col.MinimumWidth = 150; break;
                        case "MoTaChucNang":
                            col.HeaderText = "Mô Tả Chức Năng";
                            col.MinimumWidth = 200;
                            col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                            break;
                        case "DiaDiemLamViec": col.HeaderText = "Địa Điểm"; col.MinimumWidth = 120; break;
                        case "TrangThai": col.HeaderText = "Trạng Thái"; break;
                        case "SoNhanVien":
                            col.HeaderText = "Số Nhân Viên";
                            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                            break;
                    }
                }
            };

            Controls.Add(lblTitle);
            Controls.Add(toolbar);
            Controls.Add(dgv);

            btnSearch.Click += async (_, _) =>
            {
                try
                {
                    var kw = txtSearch.Text.Trim();
                    var data = string.IsNullOrEmpty(kw)
                        ? await _phongBanService.GetAllAsync()
                        : await _phongBanService.SearchAsync(kw);
                    dgv.DataSource = data;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Lỗi tìm kiếm: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            txtSearch.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { btnSearch.PerformClick(); e.SuppressKeyPress = true; } };

            btnAdd.Click += async (_, _) =>
            {
                using var frm = new frmPhongBan(_phongBanService);
                if (frm.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    dgv.DataSource = await _phongBanService.GetAllAsync();
                }
            };

            btnEdit.Click += async (_, _) =>
            {
                if (dgv.SelectedRows.Count == 0) return;
                if (dgv.SelectedRows[0].DataBoundItem is not PhongBanDTO dto) return;

                using var frm = new frmPhongBan(_phongBanService, dto);
                if (frm.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    dgv.DataSource = await _phongBanService.GetAllAsync();
                }
            };

            btnDelete.Click += async (_, _) =>
            {
                if (dgv.SelectedRows.Count == 0) return;
                if (dgv.SelectedRows[0].DataBoundItem is not PhongBanDTO dto) return;

                if (dto.SoNhanVien > 0)
                {
                    MessageBox.Show($"Không thể xóa phòng ban có nhân viên ({dto.SoNhanVien} người).", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (MessageBox.Show($"Bạn có chắc chắn muốn xóa phòng ban '{dto.TenPhongBan}' không?", "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;

                try
                {
                    await _phongBanService.DeleteAsync(dto.MaPhongBan);
                    dgv.DataSource = await _phongBanService.GetAllAsync();
                    MessageBox.Show("Xóa thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            try
            {
                dgv.DataSource = await _phongBanService.GetAllAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi tải dữ liệu: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
