using HRM.GUI.Integration;
using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.DAL.Context;
using HRM.GUI.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Auth;

public partial class frmLogin : Form
{
    private readonly IAuthService _authService;
    private readonly HrmApiSession _api;
    private bool _signingIn;
    private Task<bool>? _dbInitTask;

    public frmLogin(IAuthService authService, HrmApiSession api)
    {
        _authService = authService;
        _api = api;
        InitializeComponent();
        ConfigureLoginStyle();
        Shown += (_, _) => _dbInitTask ??= EnsureDatabaseReadyAsync();
    }

    internal static readonly Color CanvasBg = Color.FromArgb(237, 241, 246);      // #EDF1F6
    internal static readonly Color CardSurface = Color.White;                      // #FFFFFF
    internal static readonly Color BrandNavy = Color.FromArgb(28, 43, 76);         // #1C2B4C
    internal static readonly Color WorkBlue = Color.FromArgb(49, 87, 213);         // #3157D5
    internal static readonly Color WorkBlueHover = Color.FromArgb(39, 72, 184);    // #2748B8
    internal static readonly Color InkText = Color.FromArgb(32, 37, 43);           // #20252B
    internal static readonly Color MutedText = Color.FromArgb(98, 107, 119);       // #626B77
    internal static readonly Color LineBorder = Color.FromArgb(227, 230, 235);     // #E3E6EB
    internal static readonly Color ErrorRed = Color.FromArgb(211, 47, 47);         // #D32F2F
    internal static readonly Color SuccessGreen = Color.FromArgb(46, 125, 50);     // #2E7D32

    private void ConfigureLoginStyle()
    {
        SuspendLayout();
        Text = "HRM Suite · Đăng nhập";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        ClientSize = new Size(780, 540);
        BackColor = CanvasBg;

        Controls.Clear();

        const int cardWidth = 408;
        const int cardHeight = 442;
        const int padX = 32;
        const int innerWidth = cardWidth - (padX * 2);

        var card = new Panel
        {
            Size = new Size(cardWidth, cardHeight),
            BackColor = CanvasBg
        };
        card.Paint += PaintLoginCard;
        Controls.Add(card);

        void CenterCard() => card.Location = new Point(
            Math.Max(16, (ClientSize.Width - card.Width) / 2),
            Math.Max(16, (ClientSize.Height - card.Height) / 2));
        Resize += (_, _) => CenterCard();

        var mark = new Panel
        {
            Bounds = new Rectangle(padX, 28, 36, 36),
            BackColor = CardSurface,
            TabStop = false
        };
        var markGlyph = HrmTheme.Icon("\uE716", Color.White);
        mark.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, mark.Width - 1, mark.Height - 1);
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            path.AddRoundedRectangle(rect, new Size(6, 6));
            using var brush = new SolidBrush(BrandNavy);
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawImage(
                markGlyph,
                (mark.Width - markGlyph.Width) / 2,
                (mark.Height - markGlyph.Height) / 2);
        };

        var brandName = new Label
        {
            Text = "HRM Suite",
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = BrandNavy,
            BackColor = CardSurface,
            Bounds = new Rectangle(padX + 46, 26, innerWidth - 46, 20),
            TextAlign = ContentAlignment.MiddleLeft
        };
        var brandSubtitle = new Label
        {
            Text = "Hệ thống quản lý nhân sự",
            Font = new Font("Segoe UI", 8.75F, FontStyle.Regular),
            ForeColor = MutedText,
            BackColor = CardSurface,
            Bounds = new Rectangle(padX + 46, 46, innerWidth - 46, 18),
            TextAlign = ContentAlignment.MiddleLeft
        };

        lblTitle.Text = "Đăng nhập";
        lblTitle.Font = new Font("Segoe UI Semibold", 16F, FontStyle.Bold);
        lblTitle.ForeColor = InkText;
        lblTitle.BackColor = CardSurface;
        lblTitle.TextAlign = ContentAlignment.MiddleLeft;
        lblTitle.SetBounds(padX, 80, innerWidth, 30);

        var description = new Label
        {
            Text = "Nhập tài khoản nội bộ để tiếp tục làm việc.",
            ForeColor = MutedText,
            BackColor = CardSurface,
            Font = new Font("Segoe UI", 9.25F),
            Bounds = new Rectangle(padX, 112, innerWidth, 20),
            TextAlign = ContentAlignment.MiddleLeft
        };

        lblUser.AutoSize = false;
        lblUser.Text = "Tên đăng nhập";
        lblUser.Font = new Font("Segoe UI Semibold", 9.25F);
        lblUser.ForeColor = InkText;
        lblUser.BackColor = CardSurface;
        lblUser.SetBounds(padX, 148, innerWidth, 20);
        lblUser.TextAlign = ContentAlignment.MiddleLeft;

        txtUsername.Font = new Font("Segoe UI", 10F);
        txtUsername.PlaceholderText = "Nhập tên tài khoản";
        txtUsername.AccessibleName = lblUser.Text;
        var username = CreateLoginField(txtUsername, new Rectangle(padX, 171, innerWidth, 40), tabIndex: 2);

        lblPass.AutoSize = false;
        lblPass.Text = "Mật khẩu";
        lblPass.Font = new Font("Segoe UI Semibold", 9.25F);
        lblPass.ForeColor = InkText;
        lblPass.BackColor = CardSurface;
        lblPass.SetBounds(padX, 224, 140, 20);
        lblPass.TextAlign = ContentAlignment.MiddleLeft;

        lnkForgot.AutoSize = false;
        lnkForgot.TabIndex = 5;
        lnkForgot.Font = new Font("Segoe UI", 9F);
        lnkForgot.BackColor = CardSurface;
        lnkForgot.TextAlign = ContentAlignment.MiddleRight;
        lnkForgot.LinkColor = WorkBlue;
        lnkForgot.ActiveLinkColor = WorkBlueHover;
        lnkForgot.VisitedLinkColor = WorkBlue;
        lnkForgot.LinkBehavior = LinkBehavior.HoverUnderline;
        lnkForgot.SetBounds(padX + innerWidth - 180, 224, 180, 20);

        txtPassword.Font = new Font("Segoe UI", 10F);
        txtPassword.PlaceholderText = "Nhập mật khẩu";
        txtPassword.AccessibleName = lblPass.Text;
        var password = CreateLoginField(txtPassword, new Rectangle(padX, 247, innerWidth, 40), tabIndex: 4, btnShowPassword);

        btnLogin.TabIndex = 6;
        btnLogin.Text = "Đăng nhập";
        btnLogin.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btnLogin.SetBounds(padX, 303, innerWidth, 40);
        HrmTheme.StyleButton(btnLogin, primary: true);
        btnLogin.BackColor = WorkBlue;
        btnLogin.FlatAppearance.MouseOverBackColor = WorkBlueHover;
        HrmTheme.Round(btnLogin, 6);

        lblStatus.SetBounds(padX, 349, innerWidth, 34);
        lblStatus.Font = new Font("Segoe UI", 8.75F);
        lblStatus.ForeColor = ErrorRed;
        lblStatus.BackColor = CardSurface;
        lblStatus.TextAlign = ContentAlignment.MiddleLeft;
        lblStatus.AutoEllipsis = true;

        var supportNote = new Label
        {
            Text = "Cần cấp lại tài khoản? Liên hệ quản trị viên hệ thống.",
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = MutedText,
            BackColor = CardSurface,
            Bounds = new Rectangle(padX, 400, innerWidth, 22),
            TextAlign = ContentAlignment.MiddleLeft
        };

        card.Controls.AddRange([
            mark, brandName, brandSubtitle,
            lblTitle, description,
            lblUser, username,
            lblPass, lnkForgot, password,
            btnLogin, lblStatus, supportNote
        ]);

        ResumeLayout(true);
        CenterCard();
        ActiveControl = txtUsername;
    }

    private static void PaintLoginCard(object? sender, PaintEventArgs e)
    {
        PaintAuthCard(sender, e, dividerY: 390);
    }

    internal static void PaintAuthCard(object? sender, PaintEventArgs e, int? dividerY = null)
    {
        if (sender is not Panel card) return;
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        var rect = card.ClientRectangle;
        rect.Width -= 1;
        rect.Height -= 1;

        using var path = new System.Drawing.Drawing2D.GraphicsPath();
        path.AddRoundedRectangle(rect, new Size(8, 8));
        using var fill = new SolidBrush(CardSurface);
        using var borderPen = new Pen(LineBorder, 1f);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(borderPen, path);

        if (dividerY.HasValue)
        {
            using var dividerPen = new Pen(LineBorder, 1f);
            e.Graphics.DrawLine(dividerPen, 32, dividerY.Value, card.Width - 32, dividerY.Value);
        }
    }

    internal static Panel CreateLoginField(TextBox input, Rectangle bounds, int tabIndex, Button? toggle = null)
    {
        var field = new Panel { Bounds = bounds, TabIndex = tabIndex, BackColor = CardSurface };
        input.TabIndex = 0;
        input.BorderStyle = BorderStyle.None;
        input.BackColor = CardSurface;
        input.ForeColor = InkText;
        input.SetBounds(
            12,
            (bounds.Height - input.PreferredHeight) / 2,
            bounds.Width - (toggle is null ? 24 : 74),
            input.PreferredHeight);
        field.Controls.Add(input);

        if (toggle is not null)
        {
            HrmTheme.StyleButton(toggle);
            toggle.TabIndex = 1;
            toggle.Font = new Font("Segoe UI Semibold", 8.75F);
            toggle.SetBounds(bounds.Width - 58, 4, 52, bounds.Height - 8);
            toggle.BackColor = CardSurface;
            toggle.ForeColor = WorkBlue;
            toggle.FlatAppearance.BorderSize = 0;
            toggle.FlatAppearance.MouseOverBackColor = Color.FromArgb(238, 242, 253);
            field.Controls.Add(toggle);
        }

        input.GotFocus += (_, _) => field.Invalidate();
        input.LostFocus += (_, _) => field.Invalidate();
        field.Enter += (_, _) => field.Invalidate();
        field.Leave += (_, _) => field.Invalidate();
        field.Click += (_, _) => input.Focus();
        field.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var border = field.ClientRectangle;
            border.Inflate(-1, -1);
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            path.AddRoundedRectangle(border, new Size(6, 6));
            using var fill = new SolidBrush(CardSurface);
            e.Graphics.FillPath(fill, path);

            var focused = field.ContainsFocus;
            using var pen = new Pen(focused ? WorkBlue : LineBorder, focused ? 1.6f : 1f);
            e.Graphics.DrawPath(pen, path);
        };
        return field;
    }

    private async void OnMainFormClosed(object? sender, FormClosedEventArgs e)
    {
        if (sender is not Forms.Main.frmMain main)
        {
            Close();
            return;
        }

        main.FormClosed -= OnMainFormClosed;
        try { await _api.SignOutAsync(); }
        catch (HttpRequestException ex) { System.Diagnostics.Trace.TraceWarning("Không thể hủy phiên API: {0}", ex.StatusCode); }
        catch (TaskCanceledException) { System.Diagnostics.Trace.TraceWarning("Hết thời gian hủy phiên API."); }

        if (main.ClosedForRelogin)
        {
            txtPassword.Clear();
            lblStatus.ForeColor = ErrorRed;
            lblStatus.Text = main.SessionExpired ? "Phiên đã hết hạn hoặc bị thu hồi. Vui lòng đăng nhập lại." : string.Empty;
            btnLogin.Enabled = true;
            Show();
            return;
        }

        Close();
    }

    private async void btnLogin_Click(object? sender, EventArgs e)
    {
        await ExecuteLogin();
    }

    private async void txtPassword_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            await ExecuteLogin();
        }
    }
    private void btnShowPassword_Click(object? sender, EventArgs e)
    {
        if (txtPassword.PasswordChar == '●')
        {
            txtPassword.PasswordChar = '\0';
            btnShowPassword.Text = "Ẩn"; // Hide password text
        }
        else
        {
            txtPassword.PasswordChar = '●';
            btnShowPassword.Text = "Hiện"; // Show password text
        }
    }

    private async Task<bool> EnsureDatabaseReadyAsync()
    {
        if (Program.ServiceProvider is null) return true;
        try
        {
            await Task.Run(async () =>
            {
                using var scope = Program.ServiceProvider.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<HrmDbContext>();
                var pending = await dbContext.Database.GetPendingMigrationsAsync();
                if (pending.Any()) await dbContext.Database.MigrateAsync();
            });
            return true;
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                lblStatus.ForeColor = ErrorRed;
                lblStatus.Text = $"Lỗi kết nối cơ sở dữ liệu: {ex.Message}";
            }
            return false;
        }
    }

    private async Task ExecuteLogin()
    {
        if (_signingIn) return;
        if (string.IsNullOrWhiteSpace(txtUsername.Text) || string.IsNullOrWhiteSpace(txtPassword.Text))
        {
            lblStatus.ForeColor = ErrorRed;
            lblStatus.Text = "Vui lòng nhập đầy đủ thông tin!";
            return;
        }

        _signingIn = true;
        var opened = false;
        try
        {
            btnLogin.Enabled = false;
            if (_dbInitTask is null || (_dbInitTask.IsCompleted && !_dbInitTask.Result))
            {
                _dbInitTask = EnsureDatabaseReadyAsync();
            }
            if (!_dbInitTask.IsCompleted)
            {
                lblStatus.ForeColor = MutedText;
                lblStatus.Text = "Đang kiểm tra kết nối dữ liệu...";
            }
            if (!await _dbInitTask) return;

            lblStatus.ForeColor = MutedText;
            lblStatus.Text = "Đang kiểm tra...";

            var username = txtUsername.Text.Trim();
            var password = txtPassword.Text;
            UserSessionDTO? session;
            if (_api.Enabled)
            {
                if (!await _api.SignInAsync(username, password))
                {
                    lblStatus.ForeColor = ErrorRed;
                    lblStatus.Text = "Tên đăng nhập, mật khẩu hoặc trạng thái tài khoản không hợp lệ.";
                    return;
                }
                session = await ResolveDesktopSessionAsync();
                if (session is null)
                {
                    lblStatus.ForeColor = ErrorRed;
                    lblStatus.Text = "Tài khoản chưa có hồ sơ Windows hợp lệ. Hãy liên hệ quản trị viên.";
                    return;
                }
            }
            else session = await _authService.LoginAsync(new LoginDTO { TenDangNhap = username, MatKhau = password });

            if (session == null)
            {
                lblStatus.ForeColor = ErrorRed;
                lblStatus.Text = "Sai tên đăng nhập hoặc mật khẩu!";
                return;
            }
            if (IsDisposed) return;
            lblStatus.Text = string.Empty;
            txtPassword.Clear();
            var frmMain = Program.ServiceProvider.GetRequiredService<Forms.Main.frmMain>();
            frmMain.SetSession(session);
            frmMain.FormClosed += OnMainFormClosed;
            frmMain.Show();
            opened = true;
            Hide();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or
            System.Text.Json.JsonException or Microsoft.Data.SqlClient.SqlException)
        {
            if (!IsDisposed)
            {
                lblStatus.ForeColor = ErrorRed;
                lblStatus.Text = "Không đăng nhập được. Kiểm tra kết nối hoặc thử lại sau.";
            }
        }
        finally
        {
            if (!opened && _api.HasSession)
            {
                try { await _api.SignOutAsync(); }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { }
            }
            _signingIn = false;
            if (!opened && !IsDisposed) btnLogin.Enabled = true;
        }
    }

    private async Task<UserSessionDTO?> ResolveDesktopSessionAsync()
    {
        var identity = await _api.ReadDesktopIdentityAsync();
        if (identity is null) return null;

        using var scope = Program.ServiceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HrmDbContext>();
        return await db.NhanVien.AsNoTracking()
            .Where(employee => employee.MaNV == identity.EmployeeCode)
            .Select(employee => new UserSessionDTO
            {
                MaNhanVien = employee.MaNhanVien,
                HoTen = identity.FullName,
                VaiTro = identity.DesktopRole,
                CanManageAccounts = identity.CanManageAccounts,
                CanReadDepartments = identity.CanReadDepartments,
                CanManageDepartments = identity.CanManageDepartments,
                CanReadEmployees = identity.CanReadEmployees,
                CanManageEmployees = identity.CanManageEmployees,
                CanReadOwnPayroll = identity.CanReadOwnPayroll,
                CanReadCalendar = identity.CanReadCalendar,
                CanManageCalendar = identity.CanManageCalendar,
                CanReadOwnPerformance = identity.CanReadOwnPerformance,
                CanManagePerformance = identity.CanManagePerformance,
                CanManageRecruitment = identity.CanManageRecruitment,
                CanReadOwnLeave = identity.CanReadOwnLeave,
                CanReadTeamLeave = identity.CanReadTeamLeave,
                CanApproveLeave = identity.CanApproveLeave,
                CanCreateOwnLeave = identity.CanCreateOwnLeave,
                CanCancelOwnLeave = identity.CanCancelOwnLeave,
                CanReadTeamPayroll = identity.CanReadTeamPayroll,
                CanReadOwnAttendance = identity.CanReadOwnAttendance,
                CanReadTeamAttendance = identity.CanReadTeamAttendance,
                CanManageAttendance = identity.CanManageAttendance,
                CanManageAttendanceNetworks = identity.CanManageAttendanceNetworks,
                TenPhongBan = employee.PhongBan == null ? null : employee.PhongBan.TenPhongBan
            }).SingleOrDefaultAsync();
    }

    private void LnkForgot_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
    {
        var frm = Program.ServiceProvider.GetRequiredService<Forms.Auth.frmQuenMatKhau>();
        frm.ShowDialog(this);
    }
}
