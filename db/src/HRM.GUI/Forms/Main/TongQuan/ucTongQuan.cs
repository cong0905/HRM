using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Main.TongQuan
{
    /// <summary>
    /// Module Dashboard (Tổng quan) - Hiển thị thống kê, biểu đồ và hoạt động hệ thống.
    /// Giao diện được xây dựng hoàn toàn bằng code (Dynamic UI) để linh hoạt trong bố cục.
    /// </summary>
    public partial class ucTongQuan : UserControl
    {
        private readonly UserSessionDTO? _session;

        // --- Khai báo các biến lưu trữ dữ liệu thống kê ---
        private DashboardSummaryDTO? _summary;          // Dữ liệu tổng hợp (4 thẻ trên cùng)
        private List<PhongBanThongKeDTO>? _phongBanData;
        private List<TangTruongNhanSuDTO>? _tangTruongData; // Dữ liệu tăng trưởng (Biểu đồ đường)
        private List<HoatDongGanDayDTO>? _hoatDongData;  // Danh sách các hoạt động mới nhất
        private List<ThongBaoDashboardDTO>? _thongBaoData; // Các thông báo hệ thống
        private List<DonNghiPhepDTO>? _pendingLeave;

        // Container chính chứa toàn bộ các thành phần (Dạng cuộn dọc)
        private Panel _mainContainer = null!;
        private bool _dashboardBuilt;
        private bool _layingOutDashboard;

        public ucTongQuan() : this(null) { }

        public ucTongQuan(UserSessionDTO? session)
        {
            InitializeComponent();
            Dock = DockStyle.Fill;
            BackColor = HrmTheme.Canvas;
            _session = session;

            // Nếu đang ở chế độ Design của Visual Studio thì không chạy logic lấy dữ liệu (tránh lỗi)
            if (UIHelper.IsDesignTime()) return;

            // Tải dữ liệu và xây dựng Dashboard khi UserControl được load
            Load += async (_, _) => await BuildDashboardAsync();
            SizeChanged += (_, _) => ApplyDashboardWidths();
            VisibleChanged += (_, _) =>
            {
                if (Visible && _dashboardBuilt)
                    ApplyDashboardWidths();
            };
        }

        /// <summary>
        /// Logic chính để lấy dữ liệu từ Service và vẽ giao diện Dashboard
        /// </summary>
        private async Task BuildDashboardAsync()
        {
            if (_dashboardBuilt) return;

            try
            {
                // Gọi Service để lấy dữ liệu đồng thời từ Database
                using var scope = Program.ServiceProvider.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<IDashboardService>();
                
                var api = scope.ServiceProvider.GetRequiredService<HrmApiSession>();
                if (api.Enabled)
                    (_summary, _phongBanData, _tangTruongData) = await ApiWorkforceDashboard.LoadAsync(api);
                else
                {
                    _summary = await svc.GetSummaryAsync();
                    _phongBanData = await svc.GetNhanVienTheoPhongBanAsync();
                    _tangTruongData = await svc.GetTangTruongNhanSuAsync(6);
                }
                _hoatDongData = await svc.GetHoatDongGanDayAsync(5);    // Lấy 5 hoạt động mới nhất
                _thongBaoData = await svc.GetThongBaoAsync();
                if (UIHelper.IsAdmin(_session))
                {
                    try { _pendingLeave = await scope.ServiceProvider.GetRequiredService<IDonNghiPhepService>().GetPendingAsync(); }
                    catch (Exception error) { System.Diagnostics.Trace.WriteLine(error.Message); }
                }
            }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing) return;
                Controls.Clear();
                Controls.Add(new Label
                {
                    Text = $"Lỗi tải dữ liệu Dashboard: {ex.Message}",
                    ForeColor = Color.Red,
                    AutoSize = true,
                    Location = new Point(20, 20)
                });
                return;
            }

            if (IsDisposed || Disposing) return;
            Controls.Clear();

            // Khởi tạo container chính dạng FlowLayoutPanel (cuộn dọc tự động)
            _mainContainer = new Panel
            {
                Name = "dashboardScroll",
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(20, 18, 20, 24)
            };
            Controls.Add(_mainContainer);
            _mainContainer.Resize += (_, _) => ApplyDashboardWidths();

            _mainContainer.Controls.Add(CreateWelcomePanel());

            // 2. Thêm HÀNG THỐNG KÊ NHANH (4 Card)
            _mainContainer.Controls.Add(CreateSummaryCards());

            // 3. Thêm HÀNG BIỂU ĐỒ (Tròn & Đường)
            _mainContainer.Controls.Add(CreateChartsRow());
            _mainContainer.Controls.Add(CreateOperationsRow());

            // 4. Thêm HÀNG DƯỚI CÙNG (Hoạt động, Lịch, Thông báo)
            _mainContainer.Controls.Add(CreateBottomRow());

            _dashboardBuilt = true;
            ApplyDashboardWidths();
        }

        private int GetDashboardContentWidth()
        {
            var pad = _mainContainer?.Padding ?? new Padding(15);
            var w = ClientSize.Width;
            if (w < 200 && Parent is Control parent)
                w = parent.ClientSize.Width;
            if (w < 200)
                w = 900;
            return Math.Max(300, w - pad.Horizontal - SystemInformation.VerticalScrollBarWidth - 3);
        }

        private void ApplyDashboardWidths()
        {
            if (_mainContainer == null || _mainContainer.IsDisposed || !_dashboardBuilt || _layingOutDashboard)
                return;

            _layingOutDashboard = true;
            var rowWidth = GetDashboardContentWidth();
            var scrollY = -_mainContainer.AutoScrollPosition.Y;
            _mainContainer.AutoScrollPosition = Point.Empty;
            _mainContainer.SuspendLayout();
            _mainContainer.AutoScroll = false;
            var y = _mainContainer.Padding.Top;
            foreach (Control c in _mainContainer.Controls)
            {
                c.Width = rowWidth;
                y += c.Margin.Top;
                c.Location = new Point(_mainContainer.Padding.Left, y);
                y += c.Height + c.Margin.Bottom;
            }
            _mainContainer.AutoScrollMinSize = new Size(0, y + _mainContainer.Padding.Bottom);
            _mainContainer.AutoScroll = true;
            _mainContainer.ResumeLayout(true);
            _mainContainer.AutoScrollPosition = new Point(0, scrollY);
            _layingOutDashboard = false;
        }

        private Panel CreateWelcomePanel()
        {
            var banner = CreateRoundedPanel();
            banner.Margin = new Padding(0, 0, 0, 16);
            var title = new Label
            {
                Text = _session is null ? "Tổng quan hệ thống" : $"Xin chào, {_session.HoTen}",
                AccessibleName = "Tổng quan hệ thống", AutoEllipsis = true,
                Font = new Font("Segoe UI", 21, FontStyle.Bold), ForeColor = HrmTheme.Navy,
                TextAlign = ContentAlignment.MiddleLeft
            };
            var today = DateTime.UtcNow.AddHours(7).ToString("dddd, dd/MM/yyyy", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
            var date = new Label { Text = today, ForeColor = HrmTheme.Blue, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
            var actions = new FlowLayoutPanel { WrapContents = true, FlowDirection = FlowDirection.LeftToRight };
            var actionsLabel = new Label { Text = "Truy cập nhanh", ForeColor = HrmTheme.Muted,
                Font = new Font("Segoe UI", 9, FontStyle.Bold) };

            void Action(string text, string glyph, int width, Action onClick, bool primary = false)
            {
                var button = new Button { Text = text, AccessibleName = text, Size = new Size(width, 33),
                    Image = HrmTheme.Icon(glyph, primary ? Color.White : HrmTheme.Blue), TextImageRelation = TextImageRelation.ImageBeforeText,
                    Margin = new Padding(0, 0, 8, 7), Padding = new Padding(2, 0, 2, 0) };
                HrmTheme.StyleButton(button, primary);
                HrmTheme.Round(button, 8);
                button.Click += (_, _) => onClick();
                actions.Controls.Add(button);
            }

            if (_session is not null)
            {
                bool isAdmin = UIHelper.IsAdmin(_session);
                if (isAdmin)
                    Action("Thêm nhân viên", "\uE716", 135, () =>
                    {
                        using var form = Program.ServiceProvider.GetRequiredService<frmThemNhanVien>();
                        if (form.ShowDialog(FindForm()) == DialogResult.OK)
                            (ParentForm as frmMain)?.NavigateTo("Nhân viên");
                    }, primary: true);
                Action("Chấm công", "\uE823", 104, () => (ParentForm as frmMain)?.NavigateTo("Chấm công"));
                Action(isAdmin ? "Duyệt nghỉ phép" : "Nghỉ phép", "\uE787", 135, () => (ParentForm as frmMain)?.NavigateTo("Nghỉ phép"));
                Action("Bảng lương", "\uE8C7", 105, () => (ParentForm as frmMain)?.NavigateTo("Bảng lương"));
            }

            banner.Controls.AddRange([date, title, actionsLabel, actions]);
            void LayoutBanner()
            {
                bool wide = banner.Width >= 790;
                int left = wide ? banner.Width - 320 : 20;
                int top = wide ? 13 : 77;
                date.SetBounds(20, 15, 275, 24);
                title.SetBounds(20, 38, Math.Max(140, (wide ? left : banner.Width) - 40), 43);
                actionsLabel.SetBounds(left, top, 150, 21);
                actions.SetBounds(left - 1, top + 21, Math.Max(0, banner.Width - left - 15), wide ? 83 : 43);
                var height = wide ? 129 : 153;
                if (banner.Height != height) banner.Height = height;
            }
            banner.SizeChanged += (_, _) => LayoutBanner();
            LayoutBanner();
            return banner;
        }

        private static TableLayoutPanel CreateCardGrid(IReadOnlyList<Control> cards, int rowHeight, int cardWidth, int maxColumns)
        {
            var grid = new TableLayoutPanel { Margin = new Padding(0, 0, 0, 5) };
            var columns = 0;
            void Rearrange()
            {
                var next = Math.Clamp(grid.Width / cardWidth, 1, maxColumns);
                if (next == columns) return;
                columns = next;
                var rows = (cards.Count + columns - 1) / columns;
                grid.SuspendLayout();
                grid.Controls.Clear();
                grid.ColumnStyles.Clear();
                grid.RowStyles.Clear();
                grid.ColumnCount = columns;
                grid.RowCount = rows;
                for (var c = 0; c < columns; ++c)
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
                for (var r = 0; r < rows; ++r)
                    grid.RowStyles.Add(new RowStyle(SizeType.Absolute, rowHeight));
                for (var i = 0; i < cards.Count; ++i)
                {
                    cards[i].Dock = DockStyle.Fill;
                    cards[i].Margin = new Padding(0, 0, i % columns == columns - 1 ? 0 : 11, 10);
                    grid.Controls.Add(cards[i], i % columns, i / columns);
                }
                grid.Height = rows * rowHeight;
                grid.ResumeLayout(true);
            }
            grid.SizeChanged += (_, _) => Rearrange();
            Rearrange();
            return grid;
        }

        /// <summary>
        /// Tạo hàng chứa 4 thẻ thống kê nhanh (Nhân viên, Đi làm, Nghỉ phép, Đi muộn)
        /// </summary>
        private TableLayoutPanel CreateSummaryCards()
        {
            var panels = new List<Control>();

            // Định nghĩa dữ liệu cho từng thẻ
            var cards = new[]
            {
                new { Title = "Tổng nhân viên", Value = _summary!.TongNhanVien.ToString(),
                      SubText = $"{_summary.PhanTramTangNV:+0.#;-0.#;0}%\nso với tháng trước", SubColor = HrmTheme.Muted,
                      AccentColor = HrmTheme.Blue },
                new { Title = "Đi làm hôm nay", Value = _summary.DiLamHomNay.ToString(),
                      SubText = $"{_summary.PhanTramDiLam}% tổng nhân viên", SubColor = HrmTheme.Muted,
                      AccentColor = Color.FromArgb(46, 204, 113) },
                new { Title = "Đang nghỉ phép", Value = _summary.NghiPhepHomNay.ToString(),
                      SubText = $"{_summary.ChenhLechNghiPhep:+0;-0;0} so với hôm qua",
                      SubColor = HrmTheme.Muted,
                      AccentColor = Color.FromArgb(243, 156, 18) },
                new { Title = "Đi muộn hôm nay", Value = _summary.DiMuonHomNay.ToString(),
                      SubText = $"{_summary.ChenhLechDiMuon:+0;-0;0} so với hôm qua",
                      SubColor = HrmTheme.Muted,
                      AccentColor = Color.FromArgb(231, 76, 60) },
            };

            for (int i = 0; i < 4; i++)
            {
                var card = cards[i];
                var pnl = CreateRoundedPanel(); // Tạo panel bo góc
                pnl.Dock = DockStyle.Fill;


                var content = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1,
                    Padding = new Padding(12, 8, 12, 8) };
                content.RowStyles.Add(new RowStyle(SizeType.Absolute, 10));
                content.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
                content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                content.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
                content.Controls.Add(new Panel { BackColor = card.AccentColor, Size = new Size(28, 3),
                    Margin = new Padding(0, 3, 0, 0) }, 0, 0);
                content.Controls.Add(new Label { Text = card.Title, Dock = DockStyle.Fill,
                    Font = new Font("Segoe UI", 10), ForeColor = HrmTheme.Muted,
                    Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
                content.Controls.Add(new Label { Text = card.Value, Dock = DockStyle.Fill,
                    Font = new Font("Segoe UI", 24, FontStyle.Bold), ForeColor = HrmTheme.Navy,
                    Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
                content.Controls.Add(new Label { Text = card.SubText, Dock = DockStyle.Fill,
                    Font = new Font("Segoe UI", 8), ForeColor = card.SubColor,
                    Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft }, 0, 3);
                pnl.Controls.Add(content);

                panels.Add(pnl);
            }

            return CreateCardGrid(panels, 127, 154, 4);
        }

        /// <summary>
        /// Bố trí thống kê phòng ban và biểu đồ tăng trưởng theo chiều rộng cửa sổ.
        /// </summary>
        private TableLayoutPanel CreateChartsRow()
        {
            var departmentCard = CreateChartCard("Nhân viên theo phòng ban", out var departmentBody);
            departmentBody.AutoScroll = true;
            if (_phongBanData is not { Count: > 0 })
                departmentBody.Controls.Add(new Label { Text = "Chưa có dữ liệu phòng ban", Dock = DockStyle.Top, ForeColor = HrmTheme.Muted });
            else
            {
                var rows = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = _phongBanData.Count };
                rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 74));
                for (var i = 0; i < _phongBanData.Count; ++i)
                {
                    var department = _phongBanData[i];
                    rows.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
                    var name = new Label { Text = department.TenPhongBan, Dock = DockStyle.Fill,
                        TextAlign = ContentAlignment.MiddleLeft, ForeColor = HrmTheme.Ink, Padding = new Padding(0, 0, 0, 7),
                        Margin = new Padding(0, 0, 6, 0), AutoEllipsis = true };
                    name.Paint += (_, args) =>
                    {
                        var track = new Rectangle(0, Math.Max(0, name.Height - 6), name.Width, 3);
                        using var background = new SolidBrush(HrmTheme.Tint);
                        using var indicator = new SolidBrush(HrmTheme.Blue);
                        args.Graphics.FillRectangle(background, track);
                        track.Width = (int)(track.Width * Math.Clamp(department.PhanTram / 100m, 0m, 1m));
                        args.Graphics.FillRectangle(indicator, track);
                    };
                    var value = new Label { Text = $"{department.SoNhanVien} · {department.PhanTram:0.#}%",
                        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, ForeColor = HrmTheme.Blue,
                        Font = new Font("Segoe UI", 9, FontStyle.Bold) };
                    rows.Controls.Add(name, 0, i);
                    rows.Controls.Add(value, 1, i);
                }
                departmentBody.Controls.Add(rows);
            }
            var calendarCard = CreateChartCard("Lịch tháng", out var calendarBody);
            calendarBody.Controls.Add(new VietnameseMonthCalendar { Dock = DockStyle.Fill });
            return CreateCardGrid([departmentCard, calendarCard], 326, 365, 2);
        }

        private TableLayoutPanel CreateOperationsRow()
        {
            var growth = CreateChartCard("Tăng trưởng nhân sự", out var lineCanvas);
            lineCanvas.Paint += LineChart_Paint;
            lineCanvas.SizeChanged += (_, _) => lineCanvas.Invalidate();
            if (!UIHelper.IsAdmin(_session))
                return CreateCardGrid([growth], 300, 365, 1);

            var caption = _pendingLeave is null ? "Đơn nghỉ phép chờ duyệt" : $"Đơn nghỉ phép chờ duyệt ({_pendingLeave.Count})";
            var pending = CreateChartCard(caption, out var body);
            var action = new Button { Text = "Mở duyệt nghỉ phép", Height = 36, Dock = DockStyle.Bottom };
            HrmTheme.StyleButton(action);
            action.Click += (_, _) => (ParentForm as frmMain)?.NavigateTo("Nghỉ phép");
            var rows = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, SelectionMode = SelectionMode.None,
                ForeColor = HrmTheme.Ink, IntegralHeight = false, AccessibleName = "Đơn nghỉ phép chờ duyệt" };
            if (_pendingLeave is { Count: > 0 })
                foreach (var entry in _pendingLeave.Take(6))
                    rows.Items.Add($"{entry.TenNhanVien ?? entry.MaNV ?? "Nhân viên"}   {entry.NgayBatDau:dd/MM} – {entry.NgayKetThuc:dd/MM}");
            else
                rows.Items.Add(_pendingLeave is null ? "Chưa tải được danh sách đơn nghỉ." : "Không có đơn nghỉ phép chờ duyệt.");
            body.Controls.Add(rows);
            body.Controls.Add(action);
            return CreateCardGrid([pending, growth], 300, 365, 2);
        }

        private static Panel CreateChartCard(string title, out Panel body)
        {
            var card = CreateRoundedPanel();
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
                Padding = new Padding(16, 12, 16, 12), Margin = Padding.Empty };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, Margin = Padding.Empty, AutoEllipsis = true,
                Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = HrmTheme.Navy }, 0, 0);
            body = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            layout.Controls.Add(body, 0, 1);
            card.Controls.Add(layout);
            return card;
        }

        private TableLayoutPanel CreateBottomRow()
        {
            // Cột 1: HOẠT ĐỘNG GẦN ĐÂY
            var pnlActivity = CreateRoundedPanel();
            pnlActivity.Dock = DockStyle.Fill;
            pnlActivity.Margin = new Padding(0, 0, 7, 0);
            pnlActivity.Controls.Add(new Label { Text = "Hoạt động gần đây", Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = HrmTheme.Navy, Location = new Point(15, 15), AutoSize = true });

            var activityScroll = new Panel { AutoScroll = true, BackColor = Color.White, Location = new Point(10, 50) };
            pnlActivity.Controls.Add(activityScroll);
            pnlActivity.Resize += (s, e) => { activityScroll.Size = new Size(pnlActivity.Width - 20, pnlActivity.Height - 60); };

            int ay = 0;
            if (_hoatDongData != null)
            {
                foreach (var hd in _hoatDongData)
                {
                    var itemPanel = new Panel { Location = new Point(5, ay), Height = 55, BackColor = Color.White };
                    var avatar = new Panel { Location = new Point(0, 5), Size = new Size(36, 36) };
                    avatar.Paint += (s, e) => {
                        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        using var brush = new SolidBrush(HrmTheme.Blue);
                        e.Graphics.FillEllipse(brush, 0, 0, 35, 35);
                        var initials = hd.TenNhanVien.Length > 0 ? hd.TenNhanVien[0].ToString() : "?";
                        using var font = new Font("Segoe UI", 12, FontStyle.Bold);
                        var sz = e.Graphics.MeasureString(initials, font);
                        e.Graphics.DrawString(initials, font, Brushes.White, (35 - sz.Width) / 2, (35 - sz.Height) / 2);
                    };
                    itemPanel.Controls.Add(avatar);
                    itemPanel.Controls.Add(new Label { Text = hd.TenNhanVien, Font = new Font("Segoe UI", 9, FontStyle.Bold), Location = new Point(45, 3), AutoSize = true });
                    itemPanel.Controls.Add(new Label { Text = $"{hd.MoTa}  ·  {hd.ThoiGian}", Font = new Font("Segoe UI", 8), ForeColor = Color.Gray, Location = new Point(45, 22), AutoSize = true });
                    activityScroll.Controls.Add(itemPanel);
                    ay += 55;
                }
            }

            // Cột 3: THÔNG BÁO HỆ THỐNG
            var pnlNotif = CreateRoundedPanel();
            pnlNotif.Dock = DockStyle.Fill;
            pnlNotif.Margin = new Padding(8, 0, 0, 0);
            pnlNotif.Controls.Add(new Label { Text = "Thông báo", Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = HrmTheme.Navy, Location = new Point(15, 15), AutoSize = true });
            
            var notifScroll = new Panel { AutoScroll = true, BackColor = Color.White, Location = new Point(10, 50) };
            pnlNotif.Controls.Add(notifScroll);
            pnlNotif.Resize += (s, e) => { notifScroll.Size = new Size(pnlNotif.Width - 20, pnlNotif.Height - 60); };

            int ny = 0;
            if (_thongBaoData != null)
            {
                foreach (var tb in _thongBaoData)
                {
                    var row = new Panel { Location = new Point(5, ny), Height = 45, BackColor = Color.White };
                    row.Controls.Add(new Label { Text = tb.Icon, Font = new Font("Segoe UI Emoji", 14), Location = new Point(0, 5), AutoSize = true });
                    row.Controls.Add(new Label { Text = tb.NoiDung, Font = new Font("Segoe UI", 9), Location = new Point(35, 10), AutoSize = true });
                    notifScroll.Controls.Add(row);
                    ny += 45;
                }
            }
            
            return CreateCardGrid([pnlActivity, pnlNotif], 310, 365, 2);
        }

        // 2. Vẽ biểu đồ đường (Line Chart) - Thống kê tăng trưởng 6 tháng
        private void LineChart_Paint(object? sender, PaintEventArgs e)
        {
            if (_tangTruongData == null || _tangTruongData.Count < 2) return;
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            var panel = (Panel)sender!;
            int paddingX = 40;
            int paddingY = 30;
            int chartW = panel.Width - paddingX * 2;
            int chartH = panel.Height - paddingY * 2;
            if (chartW <= 0 || chartH <= 0) return;

            int maxVal = _tangTruongData.Max(t => t.SoNhanVien);
            int minVal = _tangTruongData.Min(t => t.SoNhanVien);
            int range = Math.Max(maxVal - minVal, 1);
            int yMin = Math.Max(0, minVal - (int)(range * 0.15));
            int yMax = maxVal + (int)(range * 0.15);
            int yRange = Math.Max(yMax - yMin, 1);

            using var gridPen = new Pen(Color.FromArgb(235, 238, 242), 1);
            using var axisFont = new Font("Segoe UI", 8);

            for (int i = 0; i <= 4; i++)
            {
                int yy = paddingY + chartH - (i * chartH / 4);
                g.DrawLine(gridPen, paddingX, yy, paddingX + chartW, yy);
                int val = yMin + (i * yRange / 4);
                g.DrawString(val.ToString(), axisFont, Brushes.Gray, 5, yy - 8);
            }

            var points = new PointF[_tangTruongData.Count];
            for (int i = 0; i < _tangTruongData.Count; i++)
            {
                float x = paddingX + (float)i / (_tangTruongData.Count - 1) * chartW;
                float yNorm = (float)(_tangTruongData[i].SoNhanVien - yMin) / yRange;
                float yy = paddingY + chartH - yNorm * chartH;
                points[i] = new PointF(x, yy);

                var monthSize = g.MeasureString(_tangTruongData[i].TenThang, axisFont);
                g.DrawString(_tangTruongData[i].TenThang, axisFont, Brushes.Gray,
                    x - monthSize.Width / 2, paddingY + chartH + 8);
            }

            if (points.Length >= 2)
            {
                var fillPts = new List<PointF>(points)
                {
                    new PointF(points[^1].X, paddingY + chartH),
                    new PointF(points[0].X, paddingY + chartH)
                };
                using var fillBrush = new System.Drawing.Drawing2D.LinearGradientBrush(
                    new Rectangle(paddingX, paddingY, chartW, chartH),
                    Color.FromArgb(60, 41, 128, 185), Color.FromArgb(5, 41, 128, 185), 90f);
                g.FillPolygon(fillBrush, fillPts.ToArray());
            }

            using var linePen = new Pen(HrmTheme.Blue, 2.5f) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
            g.DrawLines(linePen, points);

            using var dotBrush = new SolidBrush(Color.White);
            using var dotPen = new Pen(HrmTheme.Blue, 2f);
            using var valFont = new Font("Segoe UI", 8, FontStyle.Bold);
            foreach (var pt in points)
            {
                g.FillEllipse(dotBrush, pt.X - 5, pt.Y - 5, 10, 10);
                g.DrawEllipse(dotPen, pt.X - 5, pt.Y - 5, 10, 10);

                var valStr = _tangTruongData[Array.IndexOf(points, pt)].SoNhanVien.ToString();
                var valSize = g.MeasureString(valStr, valFont);
                g.DrawString(valStr, valFont, Brushes.Black, pt.X - valSize.Width / 2, pt.Y - 20);
            }
        }

        /// <summary>
        /// Hàm tiện ích tạo Panel với hiệu ứng bo góc và viền nhạt
        /// </summary>
        private static Panel CreateRoundedPanel(Color? background = null)
        {
            var pnl = new Panel { BackColor = background ?? HrmTheme.Surface };
            System.Drawing.Drawing2D.GraphicsPath? outline = null;
            void ResizeOutline()
            {
                outline?.Dispose();
                outline = null;
                if (pnl.Width < 14 || pnl.Height < 14) return;
                var rect = new Rectangle(0, 0, pnl.Width - 1, pnl.Height - 1);
                outline = new System.Drawing.Drawing2D.GraphicsPath();
                outline.AddRoundedRectangle(rect, new Size(12, 12));
                var oldRegion = pnl.Region;
                pnl.Region = new Region(outline);
                oldRegion?.Dispose();
                pnl.Invalidate();
            }
            pnl.SizeChanged += (_, _) => ResizeOutline();
            pnl.Paint += (_, e) =>
            {
                if (outline is null) return;
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var pen = new Pen(background ?? HrmTheme.Line);
                e.Graphics.DrawPath(pen, outline);
            };
            pnl.Disposed += (_, _) => outline?.Dispose();
            ResizeOutline();
            return pnl;
        }
    }
}
