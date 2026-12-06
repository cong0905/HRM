using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Main.BangLuong
{
    /// <summary>Thưởng/phạt tự động theo hiệu suất — chỉ xem.</summary>
    public partial class ucThuongPhat : UserControl
    {
        private readonly IBangLuongService _bangLuongService;
        private readonly UserSessionDTO? _session;

        public ucThuongPhat() : this(null) { }

        public ucThuongPhat(UserSessionDTO? session)
        {
            InitializeComponent();
            Dock = DockStyle.Fill;
            _session = session;
            if (UIHelper.IsDesignTime())
            {
                _bangLuongService = null!;
                return;
            }
            _bangLuongService = Program.ServiceProvider.GetRequiredService<IBangLuongService>();
            Load += async (_, _) => await LoadView();
        }

        private async Task LoadView()
        {
            if (_session == null) return;

            var isAdmin = UIHelper.IsAdmin(_session);
            var now = DateTime.Now;
            BackColor = HrmTheme.Canvas;

            var isArchive = Program.ServiceProvider.GetRequiredService<HrmApiSession>().Enabled;
            var title = isArchive ? "Lịch sử thưởng phạt Windows" : isAdmin ? "Thưởng và phạt" : "Thưởng và phạt của tôi";
            var lblTitle = UIHelper.CreateModuleTitleLabel(title, new Point(20, 14));
            var toolbar = new FlowLayoutPanel { Location = new Point(20, 54), Size = new Size(Math.Max(0, Width - 40), 50),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, BackColor = HrmTheme.Surface,
                Padding = new Padding(10, 8, 10, 2), WrapContents = false };
            Label PeriodLabel(string text) => new() { Text = text, AutoSize = true, ForeColor = HrmTheme.Muted,
                Margin = new Padding(0, 7, 6, 0) };
            var numThang = new NumericUpDown
            {
                Minimum = 1, Maximum = 12, Value = now.Month,
                Width = 56, AccessibleName = "Tháng thưởng phạt", Margin = new Padding(0, 5, 12, 0)
            };
            var numNam = new NumericUpDown
            {
                Minimum = 2000, Maximum = 2100, Value = now.Year,
                Width = 70, AccessibleName = "Năm thưởng phạt", Margin = new Padding(0, 5, 12, 0)
            };
            var btnReload = HrmTheme.RegisterAction("Tải lại", 83);
            toolbar.Controls.AddRange([PeriodLabel("Tháng"), numThang, PeriodLabel("Năm"), numNam, btnReload]);

            var dgv = UIHelper.CreateStyledDataGridView("dgvThuongPhatLuong");
            dgv.ReadOnly = true;
            dgv.SetBounds(20, 118, Math.Max(0, Width - 40), Math.Max(0, Height - 138));
            dgv.AutoGenerateColumns = false;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            ConfigureThuongPhatColumns(dgv, isAdmin);
            dgv.DataBindingComplete += (_, _) => ApplyThuongPhatColumnHeaders(dgv);

            var revision = 0;
            async Task ReloadAsync()
            {
                var current = ++revision;
                try
                {
                    var thang = (int)numThang.Value;
                    var nam = (int)numNam.Value;
                    var list = isArchive
                        ? await _bangLuongService.GetStoredBangLuongAsync(thang, nam, isAdmin, _session.MaNhanVien)
                        : await _bangLuongService.GetBangLuongAsync(thang, nam, isAdmin, _session.MaNhanVien);
                    if (IsDisposed || Disposing || current != revision) return;
                    if (dgv.Columns.Count == 0)
                        ConfigureThuongPhatColumns(dgv, isAdmin);
                    dgv.DataSource = list;
                    ApplyThuongPhatColumnHeaders(dgv);
                }
                catch (Exception ex)
                {
                    if (IsDisposed || Disposing || current != revision) return;
                    MessageBox.Show($"Lỗi tải dữ liệu: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }

            btnReload.Click += async (_, _) => await ReloadAsync();
            void OnThangNamChanged(object? s, EventArgs e) => _ = ReloadAsync();
            numThang.ValueChanged += OnThangNamChanged;
            numNam.ValueChanged += OnThangNamChanged;

            Controls.AddRange([lblTitle, toolbar, dgv]);

            await ReloadAsync();
        }

        private static void ConfigureThuongPhatColumns(DataGridView dgv, bool isAdmin)
        {
            dgv.Columns.Clear();

            dgv.Columns.Add(HiddenCol("MaBangLuong"));

            if (isAdmin)
                dgv.Columns.Add(TextCol("MaNhanVien", "Mã NV", 70, fillWeight: 55));

            dgv.Columns.Add(TextCol("TenNhanVien", "Nhân viên", 160, fillWeight: 120));
            dgv.Columns.Add(TextCol("Thang", "Tháng", 50, fillWeight: 45));
            dgv.Columns.Add(MoneyCol("TongThuong", "Thưởng (VNĐ)", 90));
            dgv.Columns.Add(MoneyCol("TongPhat", "Phạt (VNĐ)", 90));
            dgv.Columns.Add(MoneyCol("ThucNhanThuongPhat", "Thực nhận (Thưởng - phạt)", 120, fillWeight: 110));
        }

        private static void ApplyThuongPhatColumnHeaders(DataGridView dgv)
        {
            var visibleProps = new HashSet<string>(StringComparer.Ordinal)
            {
                "MaBangLuong", "MaNhanVien", "TenNhanVien", "Thang",
                "TongThuong", "TongPhat", "ThucNhanThuongPhat"
            };

            foreach (DataGridViewColumn col in dgv.Columns)
            {
                var prop = col.DataPropertyName ?? col.Name;
                if (!visibleProps.Contains(prop))
                {
                    col.Visible = false;
                    continue;
                }

                if (prop == "ThucNhanThuongPhat")
                    col.HeaderText = "Thực nhận (Thưởng - phạt)";
            }
        }

        private static DataGridViewTextBoxColumn HiddenCol(string propertyName) =>
            new()
            {
                Name = propertyName,
                DataPropertyName = propertyName,
                Visible = false
            };

        private static DataGridViewTextBoxColumn TextCol(
            string propertyName,
            string headerText,
            int minimumWidth,
            int fillWeight = 80) =>
            new()
            {
                Name = propertyName,
                DataPropertyName = propertyName,
                HeaderText = headerText,
                MinimumWidth = minimumWidth,
                FillWeight = fillWeight,
                ReadOnly = true
            };

        private static DataGridViewTextBoxColumn MoneyCol(
            string propertyName,
            string headerText,
            int minimumWidth,
            int fillWeight = 90) =>
            new()
            {
                Name = propertyName,
                DataPropertyName = propertyName,
                HeaderText = headerText,
                MinimumWidth = minimumWidth,
                FillWeight = fillWeight,
                ReadOnly = true,
                DefaultCellStyle = new DataGridViewCellStyle { Format = "N0" }
            };
    }
}
