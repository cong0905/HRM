using System;
using System.Drawing;
using System.Windows.Forms;
using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;

namespace HRM.GUI.Forms.Main
{
    public class frmDoiMatKhau : Form
    {
        private readonly ITaiKhoanService _taiKhoanService;
        private readonly UserSessionDTO _session;
        private readonly HrmApiSession _api;
        private readonly TextBox _current = new() { AccessibleName = "Mật khẩu hiện tại", UseSystemPasswordChar = true };
        private bool _saving;

        private TextBox txtMatKhauMoi;
        private TextBox txtXacNhan;
        private Button btnLuu;
        private Button btnHuy;

        public frmDoiMatKhau(ITaiKhoanService taiKhoanService, UserSessionDTO session, HrmApiSession api)
        {
            _taiKhoanService = taiKhoanService;
            _session = session;
            _api = api;
            InitializeComponent();
        }

        [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(txtMatKhauMoi), nameof(txtXacNhan), nameof(btnLuu), nameof(btnHuy))]
        private void InitializeComponent()
        {
            this.Text = "Đổi mật khẩu";
            this.Size = new Size(400, 250);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;
            this.MaximizeBox = false;
            this.MinimizeBox = false;

            var lblTitle = new Label
            {
                Text = "ĐỔI MẬT KHẨU",
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = Color.FromArgb(41, 128, 185),
                Dock = DockStyle.Top,
                Height = 40,
                TextAlign = ContentAlignment.MiddleCenter
            };

            var lblMoi = new Label { Text = "Mật khẩu mới:", Left = 30, Top = 60, Width = 120 };
            txtMatKhauMoi = new TextBox { Left = 160, Top = 57, Width = 180, UseSystemPasswordChar = true };

            var lblXacNhan = new Label { Text = "Xác nhận:", Left = 30, Top = 100, Width = 120 };
            txtXacNhan = new TextBox { Left = 160, Top = 97, Width = 180, UseSystemPasswordChar = true };

            btnLuu = new Button
            {
                Text = "Lưu thay đổi",
                Left = 100,
                Top = 150,
                Width = 120,
                Height = 35,
                BackColor = Color.FromArgb(46, 204, 113),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnLuu.FlatAppearance.BorderSize = 0;
            btnLuu.Click += BtnLuu_Click;

            btnHuy = new Button
            {
                Text = "Hủy",
                Left = 230,
                Top = 150,
                Width = 80,
                Height = 35,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnHuy.Click += (s, e) => this.Close();

            this.Controls.AddRange(new Control[] { lblTitle, lblMoi, txtMatKhauMoi, lblXacNhan, txtXacNhan, btnLuu, btnHuy });
            this.AcceptButton = btnLuu;
            FormClosing += (_, e) => e.Cancel = _saving;
            HrmTheme.StyleButton(btnLuu, primary: true);
            HrmTheme.StyleButton(btnHuy);
            txtMatKhauMoi.AccessibleName = "Mật khẩu mới";
            txtXacNhan.AccessibleName = "Xác nhận mật khẩu";
            if (_api.Enabled)
            {
                ClientSize = new Size(392, 260);
                var lblCurrent = new Label { Text = "Mật khẩu hiện tại", Left = 30, Top = 61, AutoSize = true };
                _current.SetBounds(160, 57, 180, 24);
                lblMoi.Top += 39;
                txtMatKhauMoi.Top += 39;
                lblXacNhan.Top += 39;
                txtXacNhan.Top += 39;
                btnLuu.Top += 50;
                btnHuy.Top += 50;
                _current.TabIndex = 0;
                txtMatKhauMoi.TabIndex = 1;
                txtXacNhan.TabIndex = 2;
                btnLuu.TabIndex = 3;
                btnHuy.TabIndex = 4;
                Controls.AddRange([lblCurrent, _current]);
            }
        }

        private async void BtnLuu_Click(object? sender, EventArgs e)
        {
            if (_saving) return;
            var p1 = txtMatKhauMoi.Text;
            var p2 = txtXacNhan.Text;

            if (string.IsNullOrWhiteSpace(p1))
            {
                MessageBox.Show("Vui lòng nhập mật khẩu mới", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (p1 != p2)
            {
                MessageBox.Show("Xác nhận mật khẩu không khớp", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_api.Enabled && (string.IsNullOrWhiteSpace(_current.Text) || p1.Length is < 12 or > 128))
            {
                MessageBox.Show(this, "Nhập mật khẩu hiện tại. Mật khẩu mới cần từ 12 đến 128 ký tự.",
                    "Đổi mật khẩu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _saving = true;
            btnLuu.Enabled = false;
            var changed = false;
            try
            {
                if (_api.Enabled)
                {
                    changed = await _api.ChangePasswordAsync(_current.Text, p1);
                    if (!changed)
                        MessageBox.Show(this, "Kiểm tra mật khẩu hiện tại và yêu cầu của mật khẩu mới.",
                            "Không đổi được mật khẩu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else
                {
                    await _taiKhoanService.ChangePasswordAsync(_session.MaTaiKhoan, p1);
                    changed = true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, _api.Enabled ? "Không đổi được mật khẩu. Kiểm tra kết nối và đăng nhập lại nếu phiên đã hết hạn." : ex.Message,
                    "Đổi mật khẩu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { _saving = false; btnLuu.Enabled = true; }

            if (!changed) return;
            MessageBox.Show(this, _api.Enabled ? "Đã đổi mật khẩu. Hãy đăng nhập lại bằng mật khẩu mới." : "Đổi mật khẩu thành công.",
                "Đổi mật khẩu", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
