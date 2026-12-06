using System.Globalization;
using System.Text;
using HRM.BLL.Interfaces;
using HRM.Common.Constants;
using HRM.Common.DTOs;
using HRM.GUI.Forms.Chat;
using HRM.GUI.Forms.Main.BangLuong;
using HRM.GUI.Forms.Main.ChamCong;
using HRM.GUI.Forms.Main.HieuSuat;
using HRM.GUI.Forms.Main.NghiPhep;
using HRM.GUI.Forms.Main.NhanVien;
using HRM.GUI.Forms.Main.PhongBan;
using HRM.GUI.Forms.Main.PhongVan;
using HRM.GUI.Forms.Main.TaiKhoan;
using HRM.GUI.Forms.Main.TinTuyenDung;
using HRM.GUI.Forms.Main.TuyenDung;
using HRM.GUI.Forms.Main.TongQuan;
using HRM.GUI.Forms.Main.UngVien;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Main;

public partial class frmMain : Form
{
    public bool ClosedForRelogin { get; private set; }
    internal bool SessionExpired { get; private set; }

    private readonly ITaiKhoanService _taiKhoanService;
    private readonly INhanVienService _nhanVienService;
    private readonly IHieuSuatService _hieuSuatService;
    private readonly IPhongBanService _phongBanService;
    private readonly IBangLuongService _bangLuongService;
    private readonly IChamCongService _chamCongService;
    private readonly IDonNghiPhepService _donNghiPhepService;
    private readonly IPhongVanService _phongVanService;
    private UserSessionDTO? _session;
    private bool isTuyenDungExpanded = false;
    private bool isLuongExpanded = false;
    private readonly Panel _navigation = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly TextBox _menuSearch = new() { PlaceholderText = "Tìm chức năng", AccessibleName = "Tìm chức năng" };
    private readonly Button _navigationToggle = new() { AccessibleName = "Thu gọn điều hướng" };
    private readonly Button _accountButton = new() { AccessibleName = "Menu tài khoản" };
    private readonly Panel _searchHost = new();
    private readonly Label _searchHint = new() { Text = "Ctrl K", TextAlign = ContentAlignment.MiddleCenter };
    private readonly Label _brandCaption = new() { Text = "Quản lý nhân sự", AutoSize = true };
    private readonly ToolTip _tips = new();
    private bool _sidebarCompact;
    private readonly Dictionary<string, Button> _menuButtons = new(StringComparer.Ordinal);
    private static readonly Font NavigationGroupFont = new("Segoe UI", 9, FontStyle.Bold);
    private string _activePage = "Tổng quan";
    private HrmApiSession? _sharedSession;
    private System.Windows.Forms.Timer? _sessionTimer;

    public frmMain(ITaiKhoanService taiKhoanService,
                   INhanVienService nhanVienService,
                   IHieuSuatService hieuSuatService,
                   IPhongBanService phongBanService,
                   IBangLuongService bangLuongService,
                   IChamCongService chamCongService,
                   IDonNghiPhepService donNghiPhepService,
                   IPhongVanService phongVanService)
    {
        _taiKhoanService = taiKhoanService;
        _nhanVienService = nhanVienService;
        _hieuSuatService = hieuSuatService;
        _phongBanService = phongBanService;
        _bangLuongService = bangLuongService;
        _chamCongService = chamCongService;
        _donNghiPhepService = donNghiPhepService;
        _phongVanService = phongVanService;
        InitializeComponent();
        ConfigureWorkspace();
        Shown += (_, _) => MonitorSharedSession();
        Disposed += (_, _) =>
        {
            if (_sharedSession is not null) _sharedSession.SessionInvalidated -= SharedSessionInvalidated;
            _sessionTimer?.Dispose();
        };
    }

    private void MonitorSharedSession()
    {
        var api = Program.ServiceProvider.GetRequiredService<HrmApiSession>();
        if (!api.Enabled) return;
        _sharedSession = api;
        api.SessionInvalidated += SharedSessionInvalidated;
        if (!api.HasSession)
        {
            SharedSessionInvalidated(api, EventArgs.Empty);
            return;
        }
        _sessionTimer = new System.Windows.Forms.Timer { Interval = 15000 };
        _sessionTimer.Tick += async (_, _) =>
        {
            _sessionTimer.Stop();
            if (SessionExpired)
            {
                CloseRevokedWindow();
                return;
            }
            try
            {
                using var response = await api.SendAsync(HttpMethod.Get, "/api/v1/access/me");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
            {
                System.Diagnostics.Trace.TraceInformation("Kiểm tra phiên Windows: {0}", ex.GetType().Name);
            }
            finally
            {
                if (!IsDisposed && !Disposing && !SessionExpired) _sessionTimer.Start();
            }
        };
        _sessionTimer.Start();
    }

    private void SharedSessionInvalidated(object? sender, EventArgs e)
    {
        if (IsDisposed || Disposing || !IsHandleCreated) return;
        try { BeginInvoke((Action)CloseRevokedWindow); }
        catch (InvalidOperationException) when (IsDisposed || Disposing || !IsHandleCreated) { }
    }

    private void CloseRevokedWindow()
    {
        if (IsDisposed || Disposing) return;
        SessionExpired = true;
        ClosedForRelogin = true;
        _session = null;
        Enabled = false;
        pnlContent.Hide();
        Close();
        // A child dialog may be finishing a request and temporarily cancel the close.
        if (!IsDisposed && _sessionTimer is not null)
        {
            _sessionTimer.Interval = 1000;
            _sessionTimer.Start();
        }
    }

    private void ConfigureWorkspace()
    {
        DoubleBuffered = true;
        MinimumSize = new Size(920, 580);
        pnlSidebar.BackColor = HrmTheme.Navy;
        pnlSidebar.Width = 232;
        _navigation.Font = new Font("Segoe UI", 10);
        pnlContent.BackColor = HrmTheme.Canvas;

        var brand = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var symbol = new Label { Image = HrmTheme.Icon("\uE716", HrmTheme.Blue), BackColor = HrmTheme.Tint,
            Size = new Size(37, 37), Location = new Point(15, 17) };
        lblLogo.Text = "HRM";
        lblLogo.Font = new Font("Segoe UI", 16, FontStyle.Bold);
        lblLogo.TextAlign = ContentAlignment.MiddleLeft;
        lblLogo.Dock = DockStyle.None;
        lblLogo.SetBounds(62, 13, 145, 27);
        HrmTheme.Round(symbol, 8);
        brand.Controls.Add(symbol);
        brand.Controls.Add(lblLogo);
        _brandCaption.ForeColor = Color.FromArgb(209, 219, 236);
        _brandCaption.Location = new Point(64, 41);
        brand.Controls.Add(_brandCaption);
        var sidebarLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _searchHost.BackColor = HrmTheme.Tint;
        HrmTheme.Round(_searchHost, 8);
        var searchIcon = new Label { Image = HrmTheme.Icon("\uE721", HrmTheme.Muted), Location = new Point(8, 5), Size = new Size(24, 24) };
        _menuSearch.PlaceholderText = "Tìm chức năng";
        _menuSearch.Font = new Font("Segoe UI", 10);
        _menuSearch.BackColor = HrmTheme.Tint;
        _menuSearch.ForeColor = HrmTheme.Ink;
        _menuSearch.BorderStyle = BorderStyle.None;
        _searchHint.ForeColor = HrmTheme.Muted;
        _searchHint.BackColor = Color.FromArgb(223, 231, 252);
        _searchHint.Font = NavigationGroupFont;
        HrmTheme.Round(_searchHint, 5);
        _searchHost.Controls.AddRange([searchIcon, _menuSearch, _searchHint]);
        _menuSearch.TextChanged += (_, _) =>
        {
            if (_sidebarCompact && _menuSearch.TextLength > 0) ToggleSidebar();
            else SetupMenu();
        };
        _menuSearch.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                _menuSearch.Clear();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Enter && !string.IsNullOrWhiteSpace(_menuSearch.Text) &&
                _menuButtons.Values.FirstOrDefault() is Button first)
            {
                first.PerformClick();
                e.SuppressKeyPress = true;
            }
        };
        _navigation.Margin = Padding.Empty;
        sidebarLayout.Controls.Add(brand, 0, 0);
        sidebarLayout.Controls.Add(_navigation, 0, 1);
        pnlSidebar.Controls.Add(sidebarLayout);
        _navigation.SizeChanged += (_, _) => SizeMenuRows();

        pnlHeader.Height = 61;
        pnlHeader.BackColor = HrmTheme.Surface;
        lblWelcome.AutoSize = false;
        lblWelcome.AutoEllipsis = true;
        lblWelcome.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        lblWelcome.ForeColor = HrmTheme.Navy;
        lblWelcome.TextAlign = ContentAlignment.MiddleLeft;
        HrmTheme.StyleButton(_navigationToggle);
        _navigationToggle.Image = HrmTheme.Icon("\uE700", HrmTheme.Navy);
        _tips.SetToolTip(_navigationToggle, _navigationToggle.AccessibleName);
        _navigationToggle.Click += (_, _) => ToggleSidebar();
        HrmTheme.Round(_navigationToggle, 7);

        btnDoiMatKhau.Visible = btnLogout.Visible = false;
        HrmTheme.StyleButton(_accountButton);
        _accountButton.Image = HrmTheme.Icon("\uE77B", HrmTheme.Blue);
        _accountButton.TextImageRelation = TextImageRelation.ImageBeforeText;
        _accountButton.AutoEllipsis = true;
        HrmTheme.Round(_accountButton, 8);
        var account = new ContextMenuStrip { ShowImageMargin = false };
        account.Items.Add("Đổi mật khẩu", null, btnDoiMatKhau_Click);
        account.Items.Add("Đăng xuất", null, btnLogout_Click);
        _accountButton.Click += (_, _) => account.Show(_accountButton, new Point(0, _accountButton.Height));
        Disposed += (_, _) => { account.Dispose(); _tips.Dispose(); };
        pnlHeader.Controls.AddRange([_navigationToggle, _searchHost, _accountButton]);
        pnlHeader.SizeChanged += (_, _) => LayoutHeader();
        LayoutHeader();
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.K)
            {
                _menuSearch.Focus();
                _menuSearch.SelectAll();
                e.SuppressKeyPress = true;
            }
        };
    }

    private void LayoutHeader()
    {
        var width = pnlHeader.ClientSize.Width;
        _navigationToggle.SetBounds(16, 12, 38, 37);
        _accountButton.SetBounds(width - 194, 12, 178, 37);
        var searchWidth = Math.Clamp(width - 440, 150, 350);
        var searchLeft = Math.Max(179, _accountButton.Left - searchWidth - 16);
        _searchHost.SetBounds(searchLeft, 13, searchWidth, 35);
        _searchHint.SetBounds(searchWidth - 45, 7, 38, 21);
        _menuSearch.SetBounds(35, 8, Math.Max(60, searchWidth - 87), 24);
        lblWelcome.SetBounds(64, 8, searchLeft - 74, 45);
        var breadcrumb = $"Trang chủ / {_activePage}";
        lblWelcome.Text = TextRenderer.MeasureText(breadcrumb, lblWelcome.Font).Width <= lblWelcome.Width
            ? breadcrumb : _activePage;
    }

    private void ToggleSidebar()
    {
        _sidebarCompact = !_sidebarCompact;
        pnlSidebar.Width = _sidebarCompact ? 68 : 232;
        lblLogo.Visible = _brandCaption.Visible = !_sidebarCompact;
        _navigationToggle.AccessibleName = _sidebarCompact ? "Mở rộng điều hướng" : "Thu gọn điều hướng";
        _tips.SetToolTip(_navigationToggle, _navigationToggle.AccessibleName);
        if (_sidebarCompact && _menuSearch.TextLength > 0)
        {
            _menuSearch.Clear();
            return;
        }
        SetupMenu();
    }

    private UserControl? currentModule = null;

    internal void ShowModule(UserControl newModule)
    {
        var title = newModule switch
        {
            ucTongQuan or ucTongQuanNhanVien => "Tổng quan",
            ucNhanVien => "Nhân viên",
            ucPhongBan => "Phòng ban",
            ucTaiKhoan or ucTaiKhoanChung => "Tài khoản",
            ucChamCong => "Chấm công",
            ucNghiPhep => "Nghỉ phép",
            ucLichLamViec => "Lịch làm việc",
            ucHieuSuatCaNhan => "Hiệu suất của tôi",
            ucLichSuLuongWindows => "Lịch sử lương Windows",
            ucBangLuongChung { OwnOnly: true } => "Phiếu lương của tôi",
            ucBangLuong or ucBangLuongChung => "Bảng lương",
            ucDieuChinhLuong => "Thưởng phạt",
            ucThuongPhat => "Thưởng phạt",
            ucTinTuyenDung => "Tin tuyển dụng",
            ucUngVien => "Ứng viên",
            ucPhongVan => "Phỏng vấn",
            ucTuyenDungChung recruitment => recruitment.SectionTitle,
            frmHieuSuat => "Hiệu suất",
            _ => newModule.Text
        };
        _activePage = title;
        CompleteMenuSearch();
        LayoutHeader();
        PaintActiveMenu();
        pnlContent.SuspendLayout();
        if (currentModule != null)
        {
            pnlContent.Controls.Remove(currentModule);
            currentModule.Dispose();
        }

        lblDashboard.Visible = false;

        currentModule = newModule;
        currentModule.Dock = DockStyle.Fill;
        pnlContent.Controls.Add(currentModule);
        currentModule.BringToFront();
        pnlContent.ResumeLayout(true);
    }

    private void CompleteMenuSearch()
    {
        if (_menuSearch.TextLength == 0) return;

        if (_activePage is "Tin tuyển dụng" or "Ứng viên" or "Phỏng vấn")
            isTuyenDungExpanded = true;
        if (_activePage is "Phiếu lương của tôi" or "Bảng lương" or "Lịch sử lương Windows" or "Thưởng phạt")
            isLuongExpanded = true;

        _menuSearch.Clear();
        if (_menuButtons.TryGetValue(_activePage, out var activeButton))
            _navigation.ScrollControlIntoView(activeButton);
    }

    public void SetSession(UserSessionDTO session)
    {
        _session = session;
        var role = UIHelper.IsAdmin(session) ? "Quản trị viên" : session.VaiTro;
        _accountButton.Text = $"{session.HoTen}  ▾";
        _tips.SetToolTip(_accountButton, role);
        _menuSearch.Clear();
        SetupMenu();
        
        // Mặc định hiển thị trang Tổng quan khi vừa đăng nhập
        NavigateTo("Tổng quan");
    }

    internal void NavigateTo(string page)
    {
        using var navigation = new Button { Text = page };
        MenuButton_Click(navigation, EventArgs.Empty);
    }

    private void SetupMenu()
    {
        _navigation.SuspendLayout();
        _navigation.AutoScrollPosition = Point.Empty;
        while (_navigation.Controls.Count > 0)
            _navigation.Controls[0].Dispose();
        _menuButtons.Clear();
        var query = NormalizeSearch(_menuSearch.Text.Trim());
        var searching = query.Length > 0;
        var y = 4;

        bool Matches(string title) => !searching || NormalizeSearch(title).Contains(query, StringComparison.OrdinalIgnoreCase);

        void Group(string title)
        {
            if (searching || _sidebarCompact) return;
            _navigation.Controls.Add(new Label
            {
                Text = title, Location = new Point(17, y + 5), Size = new Size(165, 20),
                Font = NavigationGroupFont, ForeColor = Color.FromArgb(184, 202, 231)
            });
            y += 29;
        }

        void Add(string title, string glyph, string? text = null, bool child = false)
        {
            if (!Matches(title)) return;
            var button = new Button
            {
                Text = _sidebarCompact ? "" : text ?? title, AccessibleName = title,
                Location = new Point(_sidebarCompact ? 6 : 10, y), Height = 37,
                FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Image = HrmTheme.Icon(glyph, Color.FromArgb(182, 205, 245)),
                ImageAlign = _sidebarCompact ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft,
                TextImageRelation = _sidebarCompact ? TextImageRelation.Overlay : TextImageRelation.ImageBeforeText,
                Padding = _sidebarCompact ? Padding.Empty : new Padding(child ? 19 : 8, 0, 4, 0),
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.MouseOverBackColor = HrmTheme.NavigationHover;
            button.Click += MenuButton_Click;
            _tips.SetToolTip(button, title);
            HrmTheme.Round(button, 7);
            _menuButtons.Add(title, button);
            _navigation.Controls.Add(button);
            y += 40;
        }

        Add("Tổng quan", "\uE80F");
        var isAdmin = UIHelper.IsAdmin(_session);
        var canReadDepartments = isAdmin || _session?.CanReadDepartments == true;
        var canReadEmployees = isAdmin || _session?.CanReadEmployees == true;
        var canManageRecruitment = CanManageRecruitment(_session);
        var canManagePerformance = CanManagePerformance(_session);
        if (canReadDepartments || canReadEmployees || _session?.CanReadOwnPerformance == true ||
            canManageRecruitment || canManagePerformance)
            Group("Nhân sự");
        if (canReadEmployees)
            Add("Nhân viên", "\uE716");
        if (canReadDepartments)
            Add("Phòng ban", "\uEC06");
        if (_session?.CanReadOwnPerformance == true)
            Add("Hiệu suất của tôi", "\uE9D2");
        if (canManageRecruitment)
        {
            if (!searching) Add("Tuyển dụng", "\uE821", isTuyenDungExpanded ? "Tuyển dụng  ▾" : "Tuyển dụng  ›");
            if (searching || isTuyenDungExpanded)
            {
                Add("Tin tuyển dụng", "\uE8A5", child: !searching);
                Add("Ứng viên", "\uE77B", child: !searching);
                Add("Phỏng vấn", "\uE8BD", child: !searching);
            }
        }
        if (canManagePerformance) Add("Hiệu suất", "\uE9D2");
        Group("Công, phép và lương");
        if (_session?.CanReadCalendar == true) Add("Lịch làm việc", "\uE787");
        if (CanOpenAttendance(_session)) Add("Chấm công", "\uE823");
        if (CanOpenAttendanceNetwork(_session)) Add("Mạng chấm công", "\uE701");
        if (CanOpenLeave(_session)) Add("Nghỉ phép", "\uE787");
        if (CanOpenPayrollPage(_session, "Lương"))
        {
            if (!searching) Add("Lương", "\uE8C7", isLuongExpanded ? "Lương  ▾" : "Lương  ›");
            if (searching || isLuongExpanded)
            {
                if (CanOpenPayrollPage(_session, "Phiếu lương của tôi"))
                    Add("Phiếu lương của tôi", "\uE8C7", child: !searching);
                if (CanOpenPayrollPage(_session, "Bảng lương"))
                    Add("Bảng lương", "\uE8C7", child: !searching);
                if (CanOpenPayrollPage(_session, "Lịch sử lương Windows"))
                    Add("Lịch sử lương Windows", "\uE81C", child: !searching);
                if (CanOpenPayrollPage(_session, "Thưởng phạt"))
                    Add("Thưởng phạt", "\uE9D5", child: !searching);
            }
        }
        Group("Hệ thống");
        if (isAdmin || _session?.CanManageAccounts == true) Add("Tài khoản", "\uE72E");
        Add("Trợ lý AI", "\uE897");
        if (_menuButtons.Count == 0)
            GroupEmpty();
        _navigation.AutoScrollMinSize = new Size(0, y + 8);
        _navigation.ResumeLayout(true);
        SizeMenuRows();
        PaintActiveMenu();
    }

    private void GroupEmpty()
    {
        _navigation.Controls.Add(new Label
        {
            Text = "Không tìm thấy chức năng", Location = new Point(14, 10), AutoSize = true,
            ForeColor = Color.White
        });
    }

    private static string NormalizeSearch(string value) =>
        string.Concat(value.Normalize(NormalizationForm.FormD)
            .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
            .Replace('đ', 'd').Replace('Đ', 'D');

    private void SizeMenuRows()
    {
        var width = _sidebarCompact ? 42 : _navigation.Width - 20 - SystemInformation.VerticalScrollBarWidth - 3;
        foreach (var button in _menuButtons.Values)
            button.Width = Math.Max(_sidebarCompact ? 38 : 80, width);
    }

    private void PaintActiveMenu()
    {
        foreach (var (name, button) in _menuButtons)
        {
            var selected = name == _activePage ||
                (name == "Lương" && !isLuongExpanded && _activePage is "Phiếu lương của tôi" or "Bảng lương" or "Thưởng phạt" or "Lịch sử lương Windows") ||
                (name == "Tuyển dụng" && !isTuyenDungExpanded && _activePage is "Tin tuyển dụng" or "Ứng viên" or "Phỏng vấn");
            button.BackColor = selected ? HrmTheme.Blue : HrmTheme.Navy;
            button.FlatAppearance.MouseOverBackColor = selected ? HrmTheme.NavigationSelected : HrmTheme.NavigationHover;
            button.ForeColor = selected ? Color.White : Color.FromArgb(229, 236, 248);
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.BorderColor = Color.FromArgb(117, 166, 243);
        }
    }

    private void btnLogout_Click(object? sender, EventArgs e)
    {
        ClosedForRelogin = true;
        Close();
    }

    private void btnDoiMatKhau_Click(object? sender, EventArgs e)
    {
        if (_session == null) return;
        var api = Program.ServiceProvider.GetRequiredService<HrmApiSession>();
        using var f = new frmDoiMatKhau(_taiKhoanService, _session, api);
        if (f.ShowDialog(this) == DialogResult.OK && api.Enabled)
            btnLogout_Click(sender, e);
    }

    private void MenuButton_Click(object? sender, EventArgs e)
    {
        if (sender is not Button btn) return;
        if (_session == null)
        {
            MessageBox.Show("Phiên đăng nhập đã hết hạn.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var session = _session;
        string text = btn.AccessibleName ?? btn.Text;

        // Xử lý Expand/Collapse menu
        if (text == "Tuyển dụng")
        {
            if (!CanManageRecruitment(session)) return;
            isTuyenDungExpanded = _sidebarCompact || !isTuyenDungExpanded;
            if (_sidebarCompact) ToggleSidebar(); else SetupMenu();
            return;
        }
        if (btn.AccessibleName == "Lương")
        {
            if (!CanOpenPayrollPage(session, text)) return;
            isLuongExpanded = _sidebarCompact || !isLuongExpanded;
            if (_sidebarCompact) ToggleSidebar(); else SetupMenu();
            return;
        }

        // Chuyển module
        UserControl? uc = null;

        if (text.Contains("Tổng quan"))
        {
            if (UIHelper.IsHROrAdmin(session))
                uc = new ucTongQuan(session);
            else
                uc = new ucTongQuanNhanVien(session);
        }
        else if (text.Contains("Nhân viên") && (UIHelper.IsAdmin(session) || session.CanReadEmployees))
            uc = new ucNhanVien(session);
        else if (text.Contains("Phòng ban") && (UIHelper.IsAdmin(session) || session.CanReadDepartments))
            uc = new ucPhongBan(session);
        else if (text == "Tài khoản")
        {
            var api = Program.ServiceProvider.GetRequiredService<HrmApiSession>();
            uc = api.Enabled ? new ucTaiKhoanChung(api, () => ShowModule(new ucNhanVien(session))) : new ucTaiKhoan(session);
        }
        else if (text == "Chấm công")
        {
            ShowAttendance();
            return;
        }
        else if (text == "Mạng chấm công")
        {
            if (CanOpenAttendanceNetwork(session))
            {
                CompleteMenuSearch();
                using var scope = Program.ServiceProvider.CreateScope();
                using var networks = new frmWhitelistMangChamCong(scope.ServiceProvider.GetRequiredService<IChamCongService>());
                networks.ShowDialog(this);
            }
            return;
        }
        else if (text == "Nghỉ phép")
        {
            ShowLeave();
            return;
        }
        else if (text == "Lịch làm việc")
        {
            ShowWorkCalendar();
            return;
        }
        else if (text == "Hiệu suất của tôi")
        {
            ShowOwnPerformance();
            return;
        }
        else if (text is "Phiếu lương của tôi" or "Bảng lương" or "Lịch sử lương Windows" or "Thưởng phạt")
        {
            if (!CanOpenPayrollPage(session, text)) return;
            uc = text switch
            {
                "Phiếu lương của tôi" => CreatePayrollModule(session, ownOnly: true),
                "Lịch sử lương Windows" => new ucLichSuLuongWindows(
                    new ApiPayrollWorkspace(Program.ServiceProvider.GetRequiredService<HrmApiSession>()), session.CanReadTeamPayroll),
                "Thưởng phạt" => CreateAdjustmentsModule(session),
                _ => CreatePayrollModule(session)
            };
        }
        else if (text is "Tin tuyển dụng" or "Ứng viên" or "Phỏng vấn")
        {
            if (!CanManageRecruitment(session)) return;
            uc = text switch
            {
                "Tin tuyển dụng" => OpenRecruitment(RecruitmentSection.Jobs, () => new ucTinTuyenDung(session)),
                "Ứng viên" => OpenRecruitment(RecruitmentSection.Candidates, () => new ucUngVien(session)),
                _ => OpenRecruitment(RecruitmentSection.Interviews, () => new ucPhongVan(session))
            };
        }
        else if (text == "Hiệu suất" && CanManagePerformance(session)) uc = new frmHieuSuat(_nhanVienService, _hieuSuatService);
        else if (text.Contains("Trợ lý AI"))
        {
            CompleteMenuSearch();
            var f = Program.ServiceProvider.GetRequiredService<frmChatBot>();
            f.Show(this);
            _ = f.SetSessionAsync(session);
            return;
        }

        if (uc != null)
        {
            ShowModule(uc);
        }
    }

    internal void ShowPayroll()
    {
        if (_session is not { } session) return;
        if (CanOpenPayrollPage(session, "Phiếu lương của tôi"))
            ShowModule(CreatePayrollModule(session, ownOnly: true));
        else if (CanOpenPayrollPage(session, "Bảng lương"))
            ShowModule(CreatePayrollModule(session));
    }

    internal void ShowWorkCalendar()
    {
        if (_session is { CanReadCalendar: true } session)
            ShowModule(new ucLichLamViec(new ApiWorkCalendar(Program.ServiceProvider.GetRequiredService<HrmApiSession>()),
                session.CanManageCalendar));
    }

    internal static bool CanOpenAttendance(UserSessionDTO? session, bool ownOnly = false) =>
        session is not null && (!SharedMode || session.CanReadOwnAttendance || (!ownOnly && session.CanReadTeamAttendance));

    internal static bool CanOpenLeave(UserSessionDTO? session, bool ownOnly = false) =>
        session is not null && (!SharedMode || session.CanReadOwnLeave || (!ownOnly && session.CanReadTeamLeave));

    private static bool CanOpenAttendanceNetwork(UserSessionDTO? session) =>
        session?.CanManageAttendanceNetworks == true && SharedMode;

    internal static bool SharedMode => Program.ServiceProvider.GetRequiredService<HrmApiSession>().Enabled;

    internal void ShowAttendance(bool ownOnly = false)
    {
        if (_session is { } session && CanOpenAttendance(session, ownOnly))
            ShowModule(ownOnly && SharedMode ? new ucChamCong(session, teamView: false) : new ucChamCong(session));
    }

    internal void ShowLeave(bool ownOnly = false)
    {
        if (_session is { } session && CanOpenLeave(session, ownOnly))
            ShowModule(ownOnly && SharedMode ? new ucNghiPhep(session, adminView: false) : new ucNghiPhep(session));
    }

    internal void ShowOwnPerformance()
    {
        if (_session?.CanReadOwnPerformance == true)
            ShowModule(new ucHieuSuatCaNhan(new ApiMyPerformance(Program.ServiceProvider.GetRequiredService<HrmApiSession>())));
    }

    internal static bool CanOpenPayrollPage(UserSessionDTO? session, string page)
    {
        if (session is null) return false;
        if (!Program.ServiceProvider.GetRequiredService<HrmApiSession>().Enabled)
            return page is "Lương" or "Bảng lương" or "Thưởng phạt";

        return page switch
        {
            "Phiếu lương của tôi" => session.CanReadOwnPayroll,
            "Bảng lương" or "Thưởng phạt" => session.CanReadTeamPayroll,
            "Lương" or "Lịch sử lương Windows" => session.CanReadOwnPayroll || session.CanReadTeamPayroll,
            _ => false
        };
    }

    private static UserControl OpenRecruitment(RecruitmentSection section, Func<UserControl> local)
    {
        var api = Program.ServiceProvider.GetRequiredService<HrmApiSession>();
        return api.Enabled ? new ucTuyenDungChung(api, section) : local();
    }

    private static bool CanManageRecruitment(UserSessionDTO? session) =>
        Program.ServiceProvider.GetRequiredService<HrmApiSession>().Enabled
            ? session?.CanManageRecruitment == true : UIHelper.IsAdmin(session);

    private static bool CanManagePerformance(UserSessionDTO? session) =>
        Program.ServiceProvider.GetRequiredService<HrmApiSession>().Enabled
            ? session?.CanManagePerformance == true : UIHelper.IsAdmin(session);

    private static UserControl CreatePayrollModule(UserSessionDTO session, bool ownOnly = false)
    {
        var api = Program.ServiceProvider.GetRequiredService<HrmApiSession>();
        return api.Enabled ? new ucBangLuongChung(api, ownOnly) : new ucBangLuong(session);
    }

    private static UserControl CreateAdjustmentsModule(UserSessionDTO session)
    {
        var api = Program.ServiceProvider.GetRequiredService<HrmApiSession>();
        return api.Enabled ? new ucDieuChinhLuong(new ApiPayrollWorkspace(api)) : new ucThuongPhat(session);
    }

}
