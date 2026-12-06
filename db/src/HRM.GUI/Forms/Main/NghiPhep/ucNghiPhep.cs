using HRM.BLL.Interfaces;
using HRM.Common.Constants;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Main.NghiPhep
{
    public partial class ucNghiPhep : UserControl
    {
        private readonly IDonNghiPhepService _donNghiPhepService;
        private readonly UserSessionDTO? _session;
        private readonly bool? _adminView;

        public ucNghiPhep() : this(null) { }

        public ucNghiPhep(UserSessionDTO? session) : this(session, null) { }

        internal ucNghiPhep(UserSessionDTO? session, bool? adminView)
        {
            InitializeComponent();
            Dock = DockStyle.Fill;
            _session = session;
            _adminView = adminView;
            if (UIHelper.IsDesignTime())
            {
                _donNghiPhepService = null!;
                return;
            }
            _donNghiPhepService = Program.ServiceProvider.GetRequiredService<IDonNghiPhepService>();
            Load += async (_, _) => await LoadView();
        }

        private async Task LoadView()
        {
            if (_session == null) return;
            BackColor = HrmTheme.Canvas;

            if (!_donNghiPhepService.SupportsLeaveGrant)
            {
                if (_adminView ?? UIHelper.IsAdmin(_session)) await LoadAdminViewAsync();
                else await LoadEmployeeViewAsync();
                return;
            }
            if (_adminView != false && _session.CanReadTeamLeave && (_adminView == true || !_session.CanReadOwnLeave))
            {
                await LoadAdminViewAsync();
                return;
            }
            if (_adminView != true && _session.CanReadOwnLeave && (_adminView == false || !_session.CanReadTeamLeave))
            {
                await LoadEmployeeViewAsync();
                return;
            }
            if (_adminView is not null || !_session.CanReadTeamLeave || !_session.CanReadOwnLeave) return;

            var tabs = new TabControl { Dock = DockStyle.Fill, Font = Font };
            var teamPage = new TabPage("Quản lý nghỉ phép");
            teamPage.Controls.Add(new ucNghiPhep(_session, adminView: true));
            var personalPage = new TabPage("Phép của tôi");
            personalPage.Controls.Add(new ucNghiPhep(_session, adminView: false));
            tabs.TabPages.Add(teamPage);
            tabs.TabPages.Add(personalPage);
            Controls.Add(tabs);
        }

        private async Task LoadAdminViewAsync()
        {
            var cardBorder = HrmTheme.Line;
            var canDecide = !_donNghiPhepService.SupportsLeaveGrant || _session?.CanApproveLeave == true;

            var lblTitle = new Label
            {
                Text = "Quản lý nghỉ phép",
                Font = new Font("Segoe UI", 17f, FontStyle.Bold),
                ForeColor = HrmTheme.Navy,
                AutoSize = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var chkTheoNgay = new CheckBox
            {
                Text = "Lọc theo khoảng ngày nghỉ",
                AutoSize = true,
                Font = new Font("Segoe UI", 9.25f),
                Margin = new Padding(0, 6, 16, 4)
            };
            var lblTu = new Label { Text = "Từ", AutoSize = true, Font = new Font("Segoe UI Semibold", 9f), Margin = new Padding(0, 10, 6, 0) };
            var dtpTu = new DateTimePicker
            {
                Width = 118,
                Enabled = false,
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Font = new Font("Segoe UI", 9.25f),
                Margin = new Padding(0, 4, 12, 0),
                Value = DateTime.Today.AddMonths(-1)
            };
            var lblDen = new Label { Text = "Đến", AutoSize = true, Font = new Font("Segoe UI Semibold", 9f), Margin = new Padding(0, 10, 6, 0) };
            var dtpDen = new DateTimePicker
            {
                Width = 118,
                Enabled = false,
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Font = new Font("Segoe UI", 9.25f),
                Margin = new Padding(0, 4, 12, 0),
                Value = DateTime.Today
            };
            var lblKw = new Label { Text = "Nhân viên", AutoSize = true, Font = new Font("Segoe UI Semibold", 9f), Margin = new Padding(0, 10, 6, 0) };
            var txtKeyword = new TextBox
            {
                Width = 280,
                MaxLength = 150,
                AccessibleName = "Tìm đơn theo nhân viên",
                Font = new Font("Segoe UI", 9.25f),
                Margin = new Padding(0, 4, 12, 0),
                PlaceholderText = "Tên hoặc mã nhân viên"
            };

            chkTheoNgay.CheckedChanged += (_, _) =>
            {
                dtpTu.Enabled = dtpDen.Enabled = chkTheoNgay.Checked;
            };

            var flowFilter = new FlowLayoutPanel
            {
                Location = new Point(20, 140),
                Width = Math.Max(400, Width - 40),
                Height = 96,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoScroll = false,
                BackColor = HrmTheme.Surface,
                Padding = new Padding(10, 6, 10, 4)
            };
            flowFilter.Controls.Add(chkTheoNgay);
            flowFilter.Controls.Add(lblTu);
            flowFilter.Controls.Add(dtpTu);
            flowFilter.Controls.Add(lblDen);
            flowFilter.Controls.Add(dtpDen);
            flowFilter.Controls.Add(lblKw);
            flowFilter.Controls.Add(txtKeyword);

            var btnTim = new Button
            {
                Text = "Tra cứu",
                Size = new Size(118, 32),
                Margin = new Padding(0, 2, 8, 0),
                BackColor = Color.FromArgb(41, 128, 185),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Semibold", 9.25f, FontStyle.Bold)
            };
            HrmTheme.StyleButton(btnTim, primary: true);

            var btnReset = new Button
            {
                Text = "Xóa bộ lọc",
                Size = new Size(104, 32),
                Margin = new Padding(0, 2, 0, 0),
                BackColor = Color.FromArgb(236, 240, 244),
                ForeColor = Color.FromArgb(55, 65, 80),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Semibold", 9.25f)
            };
            HrmTheme.StyleButton(btnReset);

            flowFilter.Controls.Add(btnTim);
            flowFilter.Controls.Add(btnReset);

            const int adminHeaderH = 52;
            const int adminFlowTop = 140;
            const int adminFlowH = 96;
            const int adminGridTop = adminFlowTop + adminFlowH + 8;
            const int adminGridBottomPad = 20;
            var metrics = HrmTheme.CreateMetrics(["Đơn trong kết quả", "Chờ duyệt", "Đã duyệt", "Từ chối"], out var values);
            metrics.SetBounds(20, 54, Math.Max(0, Width - 40), 74);
            metrics.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = adminHeaderH,
                Padding = new Padding(20, 8, 20, 8),
                BackColor = BackColor
            };
            var tblHeader = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = BackColor
            };
            tblHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tblHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, !canDecide ? 0 : _donNghiPhepService.SupportsLeaveGrant ? 362f : 238f));
            tblHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var flowApprove = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = false,
                BackColor = BackColor,
                Padding = new Padding(0, 2, 0, 0)
            };

            var dgvAll = UIHelper.CreateChamCongHistoryGrid("dgvDonNghiPhepAdmin");
            dgvAll.Dock = DockStyle.Fill;
            var adminDetails = CreateDetailsButton(dgvAll);
            adminDetails.Margin = new Padding(0, 2, 0, 0);
            flowFilter.Controls.Add(adminDetails);
            flowFilter.Controls.SetChildIndex(adminDetails, flowFilter.Controls.GetChildIndex(dtpDen) + 1);
            flowFilter.SetFlowBreak(adminDetails, true);

            var btnDuyet = new Button
            {
                Text = "Duyệt đơn",
                Size = new Size(110, 32),
                Margin = new Padding(0, 0, 8, 0),
                BackColor = Color.FromArgb(39, 174, 96),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Enabled = false,
                Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold)
            };
            HrmTheme.StyleButton(btnDuyet, primary: true);
            var btnTuChoi = new Button
            {
                Text = "Từ chối",
                Size = new Size(110, 32),
                Margin = new Padding(0),
                BackColor = Color.FromArgb(231, 76, 60),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Enabled = false,
                Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold)
            };
            HrmTheme.StyleButton(btnTuChoi);
            btnTuChoi.ForeColor = Color.Firebrick;
            btnDuyet.Visible = btnTuChoi.Visible = canDecide;
            flowApprove.Controls.AddRange([btnDuyet, btnTuChoi]);
            if (canDecide && _donNghiPhepService.SupportsLeaveGrant)
                flowApprove.Controls.Add(CreateGrantButton());
            tblHeader.Controls.Add(lblTitle, 0, 0);
            tblHeader.Controls.Add(flowApprove, 1, 0);
            pnlHeader.Controls.Add(tblHeader);

            var pnlGridOuter = new Panel
            {
                Location = new Point(20, adminGridTop),
                Size = new Size(Width - 40, Math.Max(240, ClientSize.Height - adminGridTop - adminGridBottomPad)),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = cardBorder,
                Padding = new Padding(1)
            };
            var pnlGridInner = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            dgvAll.DataBindingComplete += (_, _) => UIHelper.ApplyDonNghiPhepGridColumns(dgvAll);

            void UpdateActionButtons()
            {
                btnDuyet.Enabled = false;
                btnTuChoi.Enabled = false;
                if (dgvAll.SelectedRows.Count == 0) return;
                if (dgvAll.SelectedRows[0].DataBoundItem is not DonNghiPhepDTO dto) return;
                if (dto.TrangThai == DonNghiPhepTrangThai.ChoDuyet)
                {
                    btnDuyet.Enabled = canDecide;
                    btnTuChoi.Enabled = canDecide;
                }
            }

            dgvAll.SelectionChanged += (_, _) => UpdateActionButtons();

            async Task ReloadAsync()
            {
                DateTime? tu = chkTheoNgay.Checked ? dtpTu.Value.Date : null;
                DateTime? den = chkTheoNgay.Checked ? dtpDen.Value.Date : null;
                var kw = txtKeyword.Text.Trim();
                if (kw.Length == 0) kw = null;
                try
                {
                    var data = await _donNghiPhepService.GetAllTraCuuAsync(kw, tu, den);
                    if (IsDisposed || Disposing) return;
                    dgvAll.DataSource = data;
                    values[0].Text = data.Count.ToString("N0");
                    values[1].Text = data.Count(row => row.TrangThai == DonNghiPhepTrangThai.ChoDuyet).ToString("N0");
                    values[2].Text = data.Count(row => row.TrangThai == DonNghiPhepTrangThai.DaDuyet).ToString("N0");
                    values[3].Text = data.Count(row => row.TrangThai == DonNghiPhepTrangThai.TuChoi).ToString("N0");
                    UpdateActionButtons();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Lỗi tải dữ liệu: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }

            btnTim.Click += async (_, _) => await ReloadAsync();
            btnReset.Click += async (_, _) =>
            {
                txtKeyword.Clear();
                chkTheoNgay.Checked = false;
                await ReloadAsync();
            };

            btnDuyet.Click += async (_, _) =>
            {
                if (dgvAll.SelectedRows.Count == 0 || dgvAll.SelectedRows[0].DataBoundItem is not DonNghiPhepDTO dto)
                    return;
                if (dto.TrangThai != DonNghiPhepTrangThai.ChoDuyet) return;
                if (_donNghiPhepService.SupportsLeaveGrant)
                {
                    using var dialog = new frmChiTietDonNghiPhep(dto,
                        reason => _donNghiPhepService.ApproveAsync(dto, _session!.MaNhanVien, reason));
                    dialog.ShowDialog(FindForm());
                    if (dialog.Approved) await ReloadAsync();
                    return;
                }
                if (MessageBox.Show($"Duyệt đơn nghỉ của {dto.TenNhanVien ?? "NV"}?", "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
                try
                {
                    await _donNghiPhepService.ApproveAsync(dto, _session!.MaNhanVien);
                    MessageBox.Show("Đã duyệt đơn.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await ReloadAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            btnTuChoi.Click += async (_, _) =>
            {
                if (dgvAll.SelectedRows.Count == 0 || dgvAll.SelectedRows[0].DataBoundItem is not DonNghiPhepDTO dto)
                    return;
                if (dto.TrangThai != DonNghiPhepTrangThai.ChoDuyet) return;
                var ld = UIHelper.PromptSingleLine(FindForm()!, "Từ chối đơn", "Lý do từ chối:");
                if (string.IsNullOrWhiteSpace(ld)) return;
                try
                {
                    await _donNghiPhepService.RejectAsync(dto, _session!.MaNhanVien, ld);
                    MessageBox.Show("Đã từ chối đơn.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await ReloadAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnlGridInner.Controls.Add(dgvAll);
            pnlGridOuter.Controls.Add(pnlGridInner);

            Controls.Add(pnlHeader);
            Controls.Add(metrics);
            Controls.Add(flowFilter);
            Controls.Add(pnlGridOuter);

            await ReloadAsync();
        }

        private async Task LoadEmployeeViewAsync()
        {
            var cardBorder = HrmTheme.Line;

            var lblTitle = new Label
            {
                Text = "Nghỉ phép của tôi",
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = HrmTheme.Navy,
                AutoSize = true,
                Location = new Point(20, 12)
            };

            var btnTaoDon = new Button
            {
                Text = "Tạo đơn nghỉ",
                Size = new Size(140, 34),
                Location = new Point(20, 46),
                BackColor = Color.FromArgb(41, 128, 185),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold)
            };
            HrmTheme.StyleButton(btnTaoDon, primary: true);

            var btnHuyDon = new Button
            {
                Text = "Hủy đơn (chờ duyệt)",
                Size = new Size(180, 34),
                Location = new Point(168, 46),
                BackColor = Color.FromArgb(149, 165, 166),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold)
            };
            HrmTheme.StyleButton(btnHuyDon);
            if (_donNghiPhepService.SupportsLeaveGrant)
            {
                btnTaoDon.Visible = _session?.CanCreateOwnLeave == true;
                btnHuyDon.Visible = _session?.CanCancelOwnLeave == true;
            }

            var myGridTop = _donNghiPhepService.SupportsLeaveGrant ? 218 : 92;
            var pnlMineOuter = new Panel
            {
                Location = new Point(20, myGridTop),
                Size = new Size(Width - 40, Math.Max(220, ClientSize.Height - myGridTop - 20)),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = cardBorder,
                Padding = new Padding(1)
            };
            var pnlMineInner = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            var dgvMine = UIHelper.CreateChamCongHistoryGrid("dgvDonCuaToi");
            dgvMine.Dock = DockStyle.Fill;

            dgvMine.DataBindingComplete += (_, _) => UIHelper.ApplyDonNghiPhepGridColumns(dgvMine, personal: true);
            var details = CreateDetailsButton(dgvMine);
            details.Location = new Point(356, 46);
            details.Height = btnTaoDon.Height;

            pnlMineInner.Controls.Add(dgvMine);
            pnlMineOuter.Controls.Add(pnlMineInner);

            async Task ReloadMineAsync()
            {
                try
                {
                    var list = await _donNghiPhepService.GetByNhanVienAsync(_session!.MaNhanVien);
                    dgvMine.DataSource = null;
                    dgvMine.DataSource = list;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Lỗi tải đơn: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }

            btnTaoDon.Click += async (_, _) =>
            {
                try
                {
                    var loai = await _donNghiPhepService.GetLoaiNghiPhepAsync();
                    using var dlg = new Form
                    {
                        Text = "Tạo đơn nghỉ phép",
                        Width = 440,
                        Height = 320,
                        FormBorderStyle = FormBorderStyle.FixedDialog,
                        StartPosition = FormStartPosition.CenterParent,
                        MaximizeBox = false,
                        MinimizeBox = false
                    };
                    var lblL = new Label { Text = "Loại nghỉ", Left = 16, Top = 16, Width = 120 };
                    var cbo = new ComboBox
                    {
                        Left = 16,
                        Top = 40,
                        Width = 392,
                        DropDownStyle = ComboBoxStyle.DropDownList,
                        DisplayMember = nameof(LoaiNghiPhepDTO.TenLoaiPhep),
                        ValueMember = nameof(LoaiNghiPhepDTO.MaLoaiPhep),
                        DataSource = loai
                    };
                    var lblA = new Label { Text = "Từ ngày", Left = 16, Top = 78, Width = 100 };
                    var dtpTu = new DateTimePicker { Left = 16, Top = 100, Width = 180, Format = DateTimePickerFormat.Short };
                    var lblB = new Label { Text = "Đến ngày", Left = 220, Top = 78, Width = 100 };
                    var dtpDen = new DateTimePicker { Left = 220, Top = 100, Width = 188, Format = DateTimePickerFormat.Short };
                    var lblR = new Label { Text = "Lý do", Left = 16, Top = 136, Width = 100 };
                    var txtLyDo = new TextBox { Left = 16, Top = 158, Width = 392, Height = 80, Multiline = true, ScrollBars = ScrollBars.Vertical };
                    var btnOk = new Button { Text = "Gửi đơn", DialogResult = DialogResult.OK, Left = 220, Top = 252, Width = 92 };
                    var btnCancel = new Button { Text = "Đóng", DialogResult = DialogResult.Cancel, Left = 316, Top = 252, Width = 92 };
                    dlg.Controls.AddRange(new Control[] { lblL, cbo, lblA, dtpTu, lblB, dtpDen, lblR, txtLyDo, btnOk, btnCancel });
                    dlg.AcceptButton = btnOk;
                    dlg.CancelButton = btnCancel;
                    if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                    if (cbo.SelectedItem is not LoaiNghiPhepDTO sel) return;
                    await _donNghiPhepService.CreateAsync(_session!.MaNhanVien, sel.MaLoaiPhep, dtpTu.Value, dtpDen.Value, txtLyDo.Text);
                    MessageBox.Show("Đã gửi đơn nghỉ phép.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await ReloadMineAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Không thể tạo đơn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            btnHuyDon.Click += async (_, _) =>
            {
                if (dgvMine.SelectedRows.Count == 0)
                {
                    MessageBox.Show("Chọn một đơn để hủy.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (dgvMine.SelectedRows[0].DataBoundItem is not DonNghiPhepDTO dto) return;
                if (dto.TrangThai != DonNghiPhepTrangThai.ChoDuyet)
                {
                    MessageBox.Show("Chỉ hủy được đơn đang chờ duyệt.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                var lyDo = UIHelper.PromptSingleLine(FindForm()!, "Hủy đơn nghỉ", "Lý do hủy (tùy chọn):");
                if (lyDo == null) return;
                try
                {
                    await _donNghiPhepService.CancelAsync(dto, _session!.MaNhanVien, lyDo);
                    MessageBox.Show("Đã hủy đơn.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await ReloadMineAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            Controls.Add(lblTitle);
            Controls.Add(btnTaoDon);
            Controls.Add(btnHuyDon);
            Controls.Add(details);
            Controls.Add(pnlMineOuter);

            if (_donNghiPhepService.SupportsLeaveGrant)
                await Task.WhenAll(LoadOwnBalanceAsync(), ReloadMineAsync());
            else
                await ReloadMineAsync();
        }

        private async Task LoadOwnBalanceAsync()
        {
            var year = DateTime.UtcNow.AddHours(7).Year;
            var heading = new Label
            {
                Text = $"Quỹ phép năm {year}", AutoSize = true, Location = new Point(20, 94),
                Font = new Font("Segoe UI Semibold", 10f), ForeColor = HrmTheme.Navy
            };
            var status = new Label
            {
                AccessibleName = "Trạng thái quỹ phép", Location = new Point(20, 198),
                Size = new Size(Math.Max(0, Width - 40), 18), AutoEllipsis = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, ForeColor = HrmTheme.Muted
            };
            var refresh = new Button
            {
                Text = "Tải lại quỹ", AccessibleName = "Tải lại quỹ phép",
                Size = new Size(106, 28), Location = new Point(Width - 126, 86),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            HrmTheme.StyleButton(refresh);
            var metrics = HrmTheme.CreateMetrics(["Được cấp (ngày)", "Đã dùng (ngày)", "Còn lại (ngày)"], out var values);
            metrics.SetBounds(20, 119, Math.Max(0, Width - 40), 74);
            metrics.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.AddRange([heading, refresh, metrics, status]);

            async Task RefreshAsync()
            {
                refresh.Enabled = false;
                status.Text = "Đang tải quỹ phép…";
                foreach (var value in values) value.Text = "—";
                try
                {
                    var balance = await _donNghiPhepService.GetOwnLeaveBalanceAsync(year);
                    if (IsDisposed) return;
                    status.Text = balance is null ? "Chưa được cấp quỹ cho năm này. Liên hệ HR để kiểm tra." : "";
                    if (balance is null) return;
                    values[0].Text = balance.TongSoNgayPhep.ToString("0.##");
                    values[1].Text = balance.SoNgayDaSuDung.ToString("0.##");
                    values[2].Text = balance.SoNgayConLai.ToString("0.##");
                }
                catch (Exception)
                {
                    if (!IsDisposed) status.Text = "Không tải được quỹ phép. Chọn Tải lại quỹ để thử lại.";
                }
                finally
                {
                    if (!IsDisposed) refresh.Enabled = true;
                }
            }

            refresh.Click += async (_, _) => await RefreshAsync();
            await RefreshAsync();
        }

        private Button CreateDetailsButton(DataGridView grid)
        {
            var button = new Button { Text = "Chi tiết đơn", Size = new Size(106, 32), Enabled = false };
            HrmTheme.StyleButton(button);
            void ShowDetails(DonNghiPhepDTO leave)
            {
                using var dialog = new frmChiTietDonNghiPhep(leave, calendar:
                    _donNghiPhepService.SupportsLeaveGrant ? _donNghiPhepService.GetLeaveCalendarAsync : null);
                dialog.ShowDialog(FindForm());
            }
            grid.SelectionChanged += (_, _) => button.Enabled =
                grid.SelectedRows.Count > 0 && grid.SelectedRows[0].DataBoundItem is DonNghiPhepDTO;
            button.Click += (_, _) =>
            {
                if (grid.SelectedRows.Count > 0 && grid.SelectedRows[0].DataBoundItem is DonNghiPhepDTO leave)
                    ShowDetails(leave);
            };
            grid.CellDoubleClick += (_, args) =>
            {
                if (args.RowIndex >= 0 && grid.Rows[args.RowIndex].DataBoundItem is DonNghiPhepDTO leave)
                    ShowDetails(leave);
            };
            return button;
        }

        private Button CreateGrantButton()
        {
            var grant = new Button { Text = "Quỹ phép năm", Size = new Size(112, 32), Margin = new Padding(8, 0, 0, 0) };
            HrmTheme.StyleButton(grant);
            grant.Click += (_, _) =>
            {
                using var dialog = new frmCapQuyPhep(_donNghiPhepService);
                dialog.ShowDialog(FindForm());
            };
            return grant;
        }
    }
}
