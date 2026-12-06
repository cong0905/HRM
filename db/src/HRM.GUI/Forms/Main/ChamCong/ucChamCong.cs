using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Main.ChamCong
{
    public partial class ucChamCong : UserControl
    {
        private readonly IChamCongService _chamCongService;
        private readonly UserSessionDTO? _session;
        private readonly bool? _teamView;

        public ucChamCong() : this(null) { }

        public ucChamCong(UserSessionDTO? session) : this(session, null) { }

        internal ucChamCong(UserSessionDTO? session, bool? teamView)
        {
            InitializeComponent();
            Dock = DockStyle.Fill;
            _session = session;
            _teamView = teamView;
            if (UIHelper.IsDesignTime())
            {
                _chamCongService = null!;
                return;
            }
            _chamCongService = Program.ServiceProvider.GetRequiredService<IChamCongService>();
            Load += async (_, _) => await LoadContentAsync();
        }

        private async Task LoadContentAsync()
        {
            if (_session == null) return;
            var isAdmin = !frmMain.SharedMode && UIHelper.IsAdmin(_session);
            if (_teamView is null && _session.CanReadTeamAttendance && _session.CanReadOwnAttendance)
            {
                var tabs = new TabControl { Dock = DockStyle.Fill };
                var team = new TabPage("Quản lý chấm công");
                team.Controls.Add(new ucChamCong(_session, teamView: true));
                var own = new TabPage("Chấm công của tôi");
                own.Controls.Add(new ucChamCong(_session, teamView: false));
                tabs.TabPages.AddRange([team, own]);
                Controls.Add(tabs);
                return;
            }

            await LoadView(_teamView ?? (isAdmin || _session.CanReadTeamAttendance), isAdmin);
        }

        private async Task LoadView(bool teamView, bool isAdmin)
        {
            if (_session == null) return;
            var canManage = teamView && (isAdmin || _session.CanManageAttendance);
            var canManageNetworks = teamView && (isAdmin || _session.CanManageAttendanceNetworks);
            var cardBorder = HrmTheme.Line;
            BackColor = HrmTheme.Canvas;

            var lblModuleTitle = new Label
            {
                Text = teamView ? "Quản lý chấm công" : "Chấm công của tôi",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = HrmTheme.Navy,
                AutoSize = true,
                Location = new Point(20, 12)
            };

            const int quickTop = 52;
            const int quickHeight = 146;
            var histTop = teamView ? 139 : quickTop + quickHeight + 13;
            var metrics = HrmTheme.CreateMetrics(["Bản ghi", "Có giờ vào", "Đã ra ca", "Thiếu giờ ra"], out var metricsValues);
            metrics.SetBounds(20, 52, Math.Max(0, Width - 40), 75);
            metrics.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            metrics.Visible = teamView;

            var pnlQuickOuter = new Panel
            {
                Location = new Point(20, quickTop),
                Height = quickHeight,
                Width = Math.Max(480, Width - 40),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = cardBorder,
                Padding = new Padding(1)
            };

            var pnlQuick = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White
            };

            var lblQuickSection = new Label
            {
                Text = "Thao tác nhanh",
                Location = new Point(18, 12),
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(55, 65, 80)
            };

            var lblClock = new Label
            {
                Text = DateTime.Now.ToString("HH:mm:ss"),
                Location = new Point(18, 40),
                AutoSize = true,
                ForeColor = Color.FromArgb(30, 55, 90)
            };
            try
            {
                lblClock.Font = new Font("Consolas", 28f, FontStyle.Bold);
            }
            catch
            {
                lblClock.Font = new Font("Segoe UI", 26f, FontStyle.Bold);
            }

            var lblStatus = new Label
            {
                Text = "Đang tải...",
                Location = new Point(18, 96),
                Height = 52,
                AutoSize = false,
                Font = new Font("Segoe UI", 10f),
                ForeColor = Color.FromArgb(80, 88, 100)
            };

            var btnCheckIn = new Button
            {
                Text = "VÀO CA",
                Enabled = false,
                Size = new Size(100, 34),
                BackColor = Color.FromArgb(39, 174, 96),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            StyleClockButton(btnCheckIn, primary: true);

            var btnTanCa = new Button
            {
                Text = "TAN CA",
                Enabled = false,
                Size = new Size(100, 34),
                BackColor = Color.FromArgb(230, 126, 52),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            StyleClockButton(btnTanCa);
            var btnCheckNetwork = new Button
            {
                Text = "Kiểm tra lại mạng",
                Size = new Size(142, 34),
                Margin = new Padding(8, 0, 0, 0)
            };
            HrmTheme.StyleButton(btnCheckNetwork);

            static void StyleClockButton(Button button, bool primary = false)
            {
                void UpdateStyle()
                {
                    HrmTheme.StyleButton(button, primary);
                    if (button.Enabled) return;
                    button.BackColor = HrmTheme.Canvas;
                    button.ForeColor = HrmTheme.Muted;
                    button.Cursor = Cursors.Default;
                }
                button.EnabledChanged += (_, _) => UpdateStyle();
                UpdateStyle();
            }

            var pnlTopActions = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Padding(0),
                Padding = new Padding(0),
                BackColor = Color.Transparent,
                Visible = !teamView
            };
            btnCheckIn.Margin = new Padding(0, 0, 8, 0);
            btnTanCa.Margin = new Padding(0);
            pnlTopActions.Controls.Add(btnCheckIn);
            pnlTopActions.Controls.Add(btnTanCa);
            pnlTopActions.Controls.Add(btnCheckNetwork);

            var lblQuickFooter = new Label
            {
                Text = "Đang tải giờ ca làm…",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.25f),
                ForeColor = HrmTheme.Muted
            };

            void LayoutQuickCard()
            {
                const int pad = 18;
                lblStatus.Width = Math.Max(260, pnlQuick.Width - 36);
                lblQuickFooter.Location = new Point(pnlQuick.Width - lblQuickFooter.Width - pad, pnlQuick.Height - 22);
                if (!teamView)
                {
                    var rightAligned = pnlQuick.ClientSize.Width - pnlTopActions.PreferredSize.Width - pad;
                    pnlTopActions.Location = new Point(Math.Max(pad, rightAligned), 8);
                    lblQuickSection.Visible = pnlTopActions.Left > lblQuickSection.Right + 8;
                }
            }

            pnlQuick.Resize += (_, _) => LayoutQuickCard();
            pnlQuickOuter.Visible = !teamView;

            var serverClock = new System.Diagnostics.Stopwatch();
            DateTimeOffset? serverTimeInVietnam = null;
            if (!teamView)
            {
                var clockTimer = new System.Windows.Forms.Timer { Interval = 1000 };
                clockTimer.Tick += (_, _) =>
                {
                    if (lblClock.IsDisposed)
                    {
                        clockTimer.Stop();
                        clockTimer.Dispose();
                        return;
                    }
                    lblClock.Text = serverTimeInVietnam is { } sampled
                        ? (sampled + serverClock.Elapsed).ToString("HH:mm:ss")
                        : DateTime.Now.ToString("HH:mm:ss");
                };
                clockTimer.Start();
            }

            pnlQuick.Controls.Add(lblQuickSection);
            pnlQuick.Controls.Add(lblClock);
            pnlQuick.Controls.Add(lblStatus);
            pnlQuick.Controls.Add(lblQuickFooter);
            pnlQuick.Controls.Add(pnlTopActions);
            pnlQuickOuter.Controls.Add(pnlQuick);
            LayoutQuickCard();

            var pnlHistOuter = new Panel
            {
                Location = new Point(20, histTop),
                Size = new Size(Width - 40, Math.Max(200, ClientSize.Height - histTop - 16)),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = cardBorder,
                Padding = new Padding(1)
            };

            var pnlHistInner = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            var pnlHistHead = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                BackColor = Color.White,
                Padding = new Padding(16, 10, 16, 0)
            };
            var lblHistTitle = new Label
            {
                Text = teamView ? "Lịch sử chấm công" : "Lịch sử & Tra cứu",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI Semibold", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(55, 65, 80),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoSize = false,
                BackColor = Color.Transparent
            };
            pnlHistHead.Controls.Add(lblHistTitle);

            var pnlFilter = new Panel
            {
                Dock = DockStyle.Top,
                Height = 54,
                BackColor = Color.FromArgb(248, 250, 252)
            };
            pnlFilter.Paint += (_, e) =>
            {
                using var pen = new Pen(Color.FromArgb(232, 236, 242));
                e.Graphics.DrawLine(pen, 0, pnlFilter.Height - 1, pnlFilter.Width, pnlFilter.Height - 1);
            };

            pnlFilter.Height = canManage || canManageNetworks ? 90 : 48;
            pnlFilter.BackColor = HrmTheme.Tint;

            var dtpTu = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy",
                Width = 107, AccessibleName = "Từ ngày", Margin = new Padding(0, 3, 8, 0), Value = DateTime.Today.AddDays(-30) };
            var dtpDen = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy",
                Width = 107, AccessibleName = "Đến ngày", Margin = new Padding(0, 3, 8, 0), Value = DateTime.Today };

            Button Action(string label, int width, bool primary = false)
            {
                var button = new Button { Text = label, Size = new Size(width, 32), Margin = new Padding(0, 0, 8, 0) };
                HrmTheme.StyleButton(button, primary);
                return button;
            }
            var btnLoadHistory = Action("Áp dụng", 77);
            var today = Action("Hôm nay", 77);
            var thisMonth = Action("Tháng này", 88);
            var dates = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, WrapContents = false,
                Padding = new Padding(12, 7, 0, 0) };
            Label DateLabel(string text) => new() { Text = text, AutoSize = true, ForeColor = HrmTheme.Muted,
                Margin = new Padding(0, 6, 5, 0) };
            dates.Controls.AddRange([DateLabel("Từ ngày"), dtpTu, DateLabel("Đến ngày"), dtpDen, btnLoadHistory, today, thisMonth]);
            pnlFilter.Controls.Add(dates);

            Button? btnThemChamCong = null;
            Button? btnSuaChamCong = null;
            Button? btnWhitelist = null;
            if (canManage || canManageNetworks)
            {
                var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, WrapContents = false,
                    Padding = new Padding(12, 4, 0, 0) };
                if (canManage)
                {
                    btnThemChamCong = Action("Thêm công bù", 126, true);
                    btnSuaChamCong = Action("Sửa bản ghi", 108);
                    actions.Controls.AddRange([btnThemChamCong, btnSuaChamCong]);
                }
                if (canManageNetworks)
                {
                    btnWhitelist = Action("Mạng được phép", 128);
                    actions.Controls.Add(btnWhitelist);
                }
                pnlFilter.Controls.Add(actions);
            }

            var dgv = UIHelper.CreateChamCongHistoryGrid("dgvChamCong");
            dgv.CellFormatting += (_, args) =>
            {
                if (args.RowIndex < 0 || dgv.Columns[args.ColumnIndex].DataPropertyName != "TrangThai" ||
                    args.Value is not string status || args.CellStyle is null) return;
                bool needsAttention = status.Contains("muộn", StringComparison.CurrentCultureIgnoreCase) ||
                    status.Contains("thiếu", StringComparison.CurrentCultureIgnoreCase);
                args.CellStyle.BackColor = needsAttention ? Color.FromArgb(255, 251, 235) : HrmTheme.Tint;
                args.CellStyle.ForeColor = needsAttention ? Color.FromArgb(146, 64, 14) : HrmTheme.Navy;
            };

            pnlHistInner.Controls.Add(dgv);
            pnlHistInner.Controls.Add(pnlFilter);
            pnlHistInner.Controls.Add(pnlHistHead);
            pnlHistOuter.Controls.Add(pnlHistInner);

            UIHelper.WireChamCongHistoryTimeCellFormatting(dgv);
            dgv.DataBindingComplete += (_, _) => UIHelper.ApplyChamCongHistoryColumns(dgv, teamView);

            var loadRevision = 0;
            async Task LoadGridAsync()
            {
                var revision = ++loadRevision;
                try
                {
                    List<ChamCongDTO> data = teamView
                        ? await _chamCongService.GetAllInPeriodAsync(dtpTu.Value, dtpDen.Value)
                        : await _chamCongService.GetHistoryAsync(_session.MaNhanVien, dtpTu.Value, dtpDen.Value);
                    if (IsDisposed || Disposing || revision != loadRevision) return;
                    dgv.DataSource = data;
                    metricsValues[0].Text = data.Count.ToString("N0");
                    metricsValues[1].Text = data.Count(row => row.GioVao.HasValue).ToString("N0");
                    metricsValues[2].Text = data.Count(row => row.GioRa.HasValue).ToString("N0");
                    metricsValues[3].Text = data.Count(row => row.GioVao.HasValue && !row.GioRa.HasValue).ToString("N0");
                }
                catch (Exception ex)
                {
                    if (IsDisposed || Disposing || revision != loadRevision) return;
                    MessageBox.Show($"Lỗi tải lịch sử: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }

            async Task TryOpenChamCongEditAsync(ChamCongDTO? rowDto = null)
            {
                if (!canManage) return;

                var dto = rowDto;
                if (dto == null)
                {
                    if (dgv.SelectedRows.Count == 0)
                    {
                        MessageBox.Show("Chọn một dòng chấm công cần sửa.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    dto = dgv.SelectedRows[0].DataBoundItem as ChamCongDTO;
                }
                if (dto == null) return;

                using var dlg = new frmSuaChamCong(_chamCongService, dto);
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    await LoadGridAsync();
            }

            if (canManage)
            {
                btnThemChamCong!.Click += async (_, _) =>
                {
                    var nhanVienService = Program.ServiceProvider.GetRequiredService<INhanVienService>();
                    using var dlg = new frmThemChamCong(_chamCongService, nhanVienService);
                    if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                        await LoadGridAsync();
                };
                dgv.CellDoubleClick += async (_, e) =>
                {
                    if (e.RowIndex < 0) return;
                    if (dgv.Rows[e.RowIndex].DataBoundItem is not ChamCongDTO dto) return;
                    await TryOpenChamCongEditAsync(dto);
                };
                btnSuaChamCong!.Click += async (_, _) => await TryOpenChamCongEditAsync();
            }
            if (btnWhitelist is not null)
            {
                btnWhitelist.Click += (_, _) =>
                {
                    using var dlg = new frmWhitelistMangChamCong(_chamCongService);
                    dlg.ShowDialog(FindForm());
                };
            }

            async Task RefreshTodayAsync()
            {
                if (teamView || !btnCheckNetwork.Enabled) return;
                btnCheckNetwork.Enabled = false;
                btnCheckIn.Enabled = false;
                btnTanCa.Enabled = false;
                try
                {
                    var schedule = await _chamCongService.GetTodayShiftAsync();
                    if (schedule is not null)
                    {
                        serverTimeInVietnam = schedule.ServerTimeUtc.ToOffset(TimeSpan.FromHours(7));
                        serverClock.Restart();
                        lblClock.Text = serverTimeInVietnam.Value.ToString("HH:mm:ss");
                    }
                    lblQuickFooter.Text = schedule switch
                    {
                        null => "Chưa có giờ ca từ máy chủ.",
                        { CalendarConfigured: false } => "Chưa cấu hình lịch làm việc.",
                        { Shift: { } shift } => $"Ca làm {shift.StartsAt:HH\\:mm} – {shift.EndsAt:HH\\:mm}",
                        _ => "Hôm nay là ngày nghỉ theo lịch."
                    };
                    LayoutQuickCard();

                    if (!await _chamCongService.IsCurrentNetworkAllowedAsync())
                    {
                        lblStatus.Text = "Mạng hiện tại chưa được phép chấm công. Hãy kết nối mạng công ty rồi kiểm tra lại.";
                        btnCheckIn.Enabled = false;
                        btnTanCa.Enabled = false;
                        return;
                    }

                    if (schedule?.ApprovedLeave ??
                        await _chamCongService.HasApprovedLeaveOnDateAsync(_session.MaNhanVien, DateTime.Today))
                    {
                        lblStatus.Text = "Hôm nay: Bạn có đơn nghỉ phép đã duyệt — không cần chấm công vào/tan ca.";
                        btnCheckIn.Enabled = false;
                        btnTanCa.Enabled = false;
                        return;
                    }

                    if (schedule is { CalendarConfigured: false })
                    {
                        lblStatus.Text = "Hôm nay chưa có lịch làm việc áp dụng. Hãy liên hệ quản trị viên.";
                        return;
                    }

                    var today = await _chamCongService.GetTodayAsync(_session.MaNhanVien);
                    if (today == null)
                    {
                        lblStatus.Text = "Hôm nay: Bạn chưa chấm công. Nhấn \"VÀO CA\" để bắt đầu làm việc.";
                        btnCheckIn.Enabled = true;
                        btnTanCa.Enabled = false;
                    }
                    else if (today.GioRa == null)
                    {
                        var vao = today.GioVao?.ToString(@"hh\:mm") ?? "--";
                        lblStatus.Text = $"Hôm nay: Đã vào ca lúc {vao}. Trạng thái: {today.TrangThai}.\r\nNhấn \"TAN CA\" khi kết thúc làm việc.";
                        btnCheckIn.Enabled = false;
                        btnTanCa.Enabled = true;
                    }
                    else
                    {
                        var vao = today.GioVao?.ToString(@"hh\:mm") ?? "--";
                        var ra = today.GioRa?.ToString(@"hh\:mm") ?? "--";
                        var tong = today.TongGioLam.HasValue ? $"{today.TongGioLam:N2} giờ" : "--";
                        lblStatus.Text = $"Hôm nay: Đã hoàn tất chấm công. Vào {vao} — Ra {ra} — Tổng {tong}. Trạng thái: {today.TrangThai}.";
                        btnCheckIn.Enabled = false;
                        btnTanCa.Enabled = false;
                    }
                }
                catch (Exception ex)
                {
                    lblStatus.Text = "Lỗi: " + ex.Message;
                    lblQuickFooter.Text = "Không thể tải giờ ca làm.";
                    LayoutQuickCard();
                }
                finally
                {
                    btnCheckNetwork.Enabled = true;
                }
            }

            btnCheckNetwork.Click += async (_, _) => await RefreshTodayAsync();
            btnCheckIn.Click += async (_, _) =>
            {
                try
                {
                    var result = await _chamCongService.CheckInAsync(_session.MaNhanVien, MachineHwidHelper.GetMachineHwid());
                    if (result == null)
                        MessageBox.Show("Hôm nay bạn đã chấm công vào rồi.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    else
                        MessageBox.Show($"Chấm vào thành công lúc {result.GioVao?.ToString(@"hh\:mm")}. Trạng thái: {result.TrangThai}", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await RefreshTodayAsync();
                    await LoadGridAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            btnTanCa.Click += async (_, _) =>
            {
                try
                {
                    var result = await _chamCongService.CheckOutAsync(_session.MaNhanVien, MachineHwidHelper.GetMachineHwid());
                    if (result == null)
                        MessageBox.Show("Không thể tan ca: chưa có bản ghi vào hôm nay hoặc đã chấm ra.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    else
                        MessageBox.Show($"Tan ca thành công. Tổng giờ làm: {result.TongGioLam:N2}. Trạng thái: {result.TrangThai}", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await RefreshTodayAsync();
                    await LoadGridAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            btnLoadHistory.Click += async (_, _) => await LoadGridAsync();
            today.Click += async (_, _) =>
            {
                dtpTu.Value = dtpDen.Value = DateTime.Today;
                await LoadGridAsync();
            };
            thisMonth.Click += async (_, _) =>
            {
                var day = DateTime.Today;
                dtpTu.Value = new DateTime(day.Year, day.Month, 1);
                dtpDen.Value = day;
                await LoadGridAsync();
            };

            Controls.Add(lblModuleTitle);
            Controls.Add(metrics);
            Controls.Add(pnlQuickOuter);
            Controls.Add(pnlHistOuter);
            LayoutQuickCard();

            await RefreshTodayAsync();
            await LoadGridAsync();
        }
    }
}
