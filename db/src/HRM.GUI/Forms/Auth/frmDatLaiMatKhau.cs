using HRM.BLL.Interfaces;
using HRM.GUI.Helpers;

namespace HRM.GUI.Forms.Auth;

public class frmDatLaiMatKhau : Form
{
    private readonly IAuthService _authService;
    private TextBox txtToken;
    private TextBox txtPassword;
    private TextBox txtConfirm;
    private Button btnReset;
    private Label lblStatus;

    public frmDatLaiMatKhau(IAuthService authService)
    {
        _authService = authService;
        InitializeComponent();
    }

    // Optional: allow pre-filling token from dev flow
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string? TokenValue
    {
        get => txtToken?.Text;
        set
        {
            if (txtToken != null && value != null) txtToken.Text = value;
        }
    }

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(txtToken), nameof(txtPassword), nameof(txtConfirm), nameof(btnReset), nameof(lblStatus))]
    private void InitializeComponent()
    {
        SuspendLayout();
        Text = "HRM Suite · Đặt lại mật khẩu";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        BackColor = frmLogin.CanvasBg;
        ClientSize = new Size(460, 440);

        const int pad = 28;
        const int cardWidth = 408;
        const int cardHeight = 392;
        const int innerWidth = cardWidth - (pad * 2);

        var card = new Panel
        {
            Location = new Point((ClientSize.Width - cardWidth) / 2, (ClientSize.Height - cardHeight) / 2),
            Size = new Size(cardWidth, cardHeight),
            BackColor = frmLogin.CanvasBg
        };
        card.Paint += (s, e) => frmLogin.PaintAuthCard(s, e);
        Controls.Add(card);

        var heading = new Label
        {
            Text = "Đặt lại mật khẩu",
            Font = new Font("Segoe UI Semibold", 13.5F, FontStyle.Bold),
            ForeColor = frmLogin.InkText,
            BackColor = frmLogin.CardSurface,
            Bounds = new Rectangle(pad, 22, innerWidth, 26),
            TextAlign = ContentAlignment.MiddleLeft
        };
        var subtitle = new Label
        {
            Text = "Nhập mã OTP 6 số và thiết lập mật khẩu mới.",
            Font = new Font("Segoe UI", 9F),
            ForeColor = frmLogin.MutedText,
            BackColor = frmLogin.CardSurface,
            Bounds = new Rectangle(pad, 48, innerWidth, 20),
            TextAlign = ContentAlignment.MiddleLeft
        };

        var lblToken = new Label
        {
            Text = "Mã OTP (6 số)",
            Font = new Font("Segoe UI Semibold", 9.25F),
            ForeColor = frmLogin.InkText,
            BackColor = frmLogin.CardSurface,
            Bounds = new Rectangle(pad, 80, innerWidth, 20),
            TextAlign = ContentAlignment.MiddleLeft
        };
        txtToken = new TextBox
        {
            Font = new Font("Segoe UI", 10F),
            PlaceholderText = "Nhập mã OTP",
            AccessibleName = "Mã OTP"
        };
        var tokenField = frmLogin.CreateLoginField(txtToken, new Rectangle(pad, 102, innerWidth, 38), tabIndex: 1);

        var lblPass = new Label
        {
            Text = "Mật khẩu mới",
            Font = new Font("Segoe UI Semibold", 9.25F),
            ForeColor = frmLogin.InkText,
            BackColor = frmLogin.CardSurface,
            Bounds = new Rectangle(pad, 150, innerWidth, 20),
            TextAlign = ContentAlignment.MiddleLeft
        };
        txtPassword = new TextBox
        {
            Font = new Font("Segoe UI", 10F),
            PasswordChar = '●',
            PlaceholderText = "Nhập mật khẩu mới",
            AccessibleName = "Mật khẩu mới"
        };
        var btnTogglePass = new Button { Text = "Hiện" };
        btnTogglePass.Click += (_, _) => TogglePasswordField(txtPassword, btnTogglePass);
        var passField = frmLogin.CreateLoginField(txtPassword, new Rectangle(pad, 172, innerWidth, 38), tabIndex: 2, btnTogglePass);

        var lblConfirm = new Label
        {
            Text = "Xác nhận mật khẩu",
            Font = new Font("Segoe UI Semibold", 9.25F),
            ForeColor = frmLogin.InkText,
            BackColor = frmLogin.CardSurface,
            Bounds = new Rectangle(pad, 220, innerWidth, 20),
            TextAlign = ContentAlignment.MiddleLeft
        };
        txtConfirm = new TextBox
        {
            Font = new Font("Segoe UI", 10F),
            PasswordChar = '●',
            PlaceholderText = "Nhập lại mật khẩu mới",
            AccessibleName = "Xác nhận mật khẩu"
        };
        var btnToggleConfirm = new Button { Text = "Hiện" };
        btnToggleConfirm.Click += (_, _) => TogglePasswordField(txtConfirm, btnToggleConfirm);
        var confirmField = frmLogin.CreateLoginField(txtConfirm, new Rectangle(pad, 242, innerWidth, 38), tabIndex: 3, btnToggleConfirm);

        btnReset = new Button
        {
            Text = "Đặt lại mật khẩu",
            Font = new Font("Segoe UI", 9.75F, FontStyle.Bold),
            Bounds = new Rectangle(pad, 296, innerWidth, 38),
            TabIndex = 4
        };
        HrmTheme.StyleButton(btnReset, primary: true);
        btnReset.BackColor = frmLogin.WorkBlue;
        btnReset.FlatAppearance.MouseOverBackColor = frmLogin.WorkBlueHover;
        HrmTheme.Round(btnReset, 6);
        btnReset.Click += async (_, _) => await BtnReset_Click();
        AcceptButton = btnReset;

        lblStatus = new Label
        {
            Bounds = new Rectangle(pad, 342, innerWidth, 34),
            Font = new Font("Segoe UI", 8.75F),
            ForeColor = frmLogin.MutedText,
            BackColor = frmLogin.CardSurface,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };

        card.Controls.AddRange([
            heading, subtitle,
            lblToken, tokenField,
            lblPass, passField,
            lblConfirm, confirmField,
            btnReset, lblStatus
        ]);
        ResumeLayout(true);
        ActiveControl = txtToken;
    }

    private static void TogglePasswordField(TextBox box, Button toggle)
    {
        if (box.PasswordChar == '●')
        {
            box.PasswordChar = '\0';
            toggle.Text = "Ẩn";
        }
        else
        {
            box.PasswordChar = '●';
            toggle.Text = "Hiện";
        }
    }

    private async Task BtnReset_Click()
    {
        btnReset.Enabled = false;
        lblStatus.ForeColor = frmLogin.MutedText;
        lblStatus.Text = "Đang xử lý...";

        var token = txtToken.Text?.Trim();
        var pass = txtPassword.Text ?? string.Empty;
        var conf = txtConfirm.Text ?? string.Empty;

        if (pass != conf)
        {
            lblStatus.ForeColor = frmLogin.ErrorRed;
            lblStatus.Text = "Mật khẩu xác nhận không khớp.";
            btnReset.Enabled = true;
            return;
        }

        var ok = await _authService.ResetPasswordWithTokenAsync(token ?? string.Empty, pass);
        if (ok)
        {
            lblStatus.ForeColor = frmLogin.SuccessGreen;
            lblStatus.Text = "Đổi mật khẩu thành công.";
        }
        else
        {
            lblStatus.ForeColor = frmLogin.ErrorRed;
            lblStatus.Text = "Token không hợp lệ hoặc đã hết hạn.";
        }

        btnReset.Enabled = true;
    }
}
