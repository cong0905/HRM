using HRM.BLL.Interfaces;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Auth;

public class frmQuenMatKhau : Form
{
    private readonly IAuthService _authService;
    private readonly HrmApiSession _api;
    private TextBox txtEmail;
    private Button btnSend;
    private Label lblStatus;
    private Label lblToken;

    public frmQuenMatKhau(IAuthService authService, HrmApiSession api)
    {
        _authService = authService;
        _api = api;
        InitializeComponent();
    }

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(txtEmail), nameof(btnSend), nameof(lblStatus), nameof(lblToken))]
    private void InitializeComponent()
    {
        SuspendLayout();
        Text = "HRM Suite · Quên mật khẩu";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        BackColor = frmLogin.CanvasBg;
        ClientSize = new Size(460, 310);

        const int pad = 28;
        const int cardWidth = 408;
        const int cardHeight = 258;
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
            Text = "Quên mật khẩu",
            Font = new Font("Segoe UI Semibold", 13.5F, FontStyle.Bold),
            ForeColor = frmLogin.InkText,
            BackColor = frmLogin.CardSurface,
            Bounds = new Rectangle(pad, 22, innerWidth, 26),
            TextAlign = ContentAlignment.MiddleLeft
        };
        var subtitle = new Label
        {
            Text = "Nhập email đã đăng ký để nhận hướng dẫn đặt lại mật khẩu.",
            Font = new Font("Segoe UI", 9F),
            ForeColor = frmLogin.MutedText,
            BackColor = frmLogin.CardSurface,
            Bounds = new Rectangle(pad, 50, innerWidth, 20),
            TextAlign = ContentAlignment.MiddleLeft
        };
        var lbl = new Label
        {
            Text = "Email công ty",
            Font = new Font("Segoe UI Semibold", 9.25F),
            ForeColor = frmLogin.InkText,
            BackColor = frmLogin.CardSurface,
            Bounds = new Rectangle(pad, 84, innerWidth, 20),
            TextAlign = ContentAlignment.MiddleLeft
        };

        txtEmail = new TextBox
        {
            Font = new Font("Segoe UI", 10F),
            PlaceholderText = "ten.nhanvien@congty.com",
            AccessibleName = "Email công ty"
        };
        var emailField = frmLogin.CreateLoginField(txtEmail, new Rectangle(pad, 107, innerWidth, 40), tabIndex: 1);

        btnSend = new Button
        {
            Text = "Gửi yêu cầu",
            Font = new Font("Segoe UI", 9.75F, FontStyle.Bold),
            Bounds = new Rectangle(pad, 160, innerWidth, 38),
            TabIndex = 2
        };
        HrmTheme.StyleButton(btnSend, primary: true);
        btnSend.BackColor = frmLogin.WorkBlue;
        btnSend.FlatAppearance.MouseOverBackColor = frmLogin.WorkBlueHover;
        HrmTheme.Round(btnSend, 6);
        btnSend.Click += async (_, _) => await BtnSend_Click();
        AcceptButton = btnSend;

        lblStatus = new Label
        {
            Bounds = new Rectangle(pad, 204, innerWidth, 34),
            Font = new Font("Segoe UI", 8.75F),
            ForeColor = frmLogin.SuccessGreen,
            BackColor = frmLogin.CardSurface,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        lblToken = new Label
        {
            Bounds = new Rectangle(pad, 236, innerWidth, 18),
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            ForeColor = frmLogin.WorkBlue,
            BackColor = frmLogin.CardSurface,
            TextAlign = ContentAlignment.MiddleLeft,
            Visible = false
        };

        card.Controls.AddRange([heading, subtitle, lbl, emailField, btnSend, lblStatus, lblToken]);
        ResumeLayout(true);
        ActiveControl = txtEmail;
    }

    private async Task BtnSend_Click()
    {
        btnSend.Enabled = false;
        lblStatus.ForeColor = frmLogin.MutedText;
        lblStatus.Text = "Đang gửi...";
        var email = txtEmail.Text?.Trim();
        if (_api.Enabled)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(email) || !System.Net.Mail.MailAddress.TryCreate(email, out _))
                {
                    lblStatus.ForeColor = frmLogin.ErrorRed;
                    lblStatus.Text = "Nhập địa chỉ email hợp lệ.";
                    return;
                }
                lblStatus.ForeColor = frmLogin.SuccessGreen;
                lblStatus.Text = await _api.RequestPasswordResetAsync(email);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                lblStatus.ForeColor = frmLogin.ErrorRed;
                lblStatus.Text = "Không gửi được yêu cầu. Vui lòng thử lại.";
            }
            finally { if (!IsDisposed) btnSend.Enabled = true; }
            return;
        }
        var token = await _authService.SendPasswordResetAsync(email ?? string.Empty);
        if (token == null)
        {
            lblStatus.ForeColor = frmLogin.SuccessGreen;
            lblStatus.Text = "Mã xác nhận (OTP) gồm 6 chữ số đã được gửi đến email của bạn.";
            lblToken.Text = string.Empty;
        }
        else
        {
            // Dev mode: show token and open reset form
            lblStatus.ForeColor = frmLogin.SuccessGreen;
            lblStatus.Text = "Token tạo thành công (dev mode).";
            lblToken.Text = $"Mã OTP: {token}";
        }
        
        // Open the reset form so the user can enter the OTP and new password
        var resetForm = Program.ServiceProvider.GetRequiredService<Forms.Auth.frmDatLaiMatKhau>();
        resetForm.ShowDialog(this);
        btnSend.Enabled = true;
    }

    // For display only
    public void SetTokenVisible(bool visible)
    {
        lblToken.Visible = visible;
    }
}
