using HRM.Common.Constants;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;

namespace HRM.GUI.Forms.Main.NghiPhep;

internal sealed class frmChiTietDonNghiPhep : Form
{
    public bool Approved { get; private set; }

    public frmChiTietDonNghiPhep(DonNghiPhepDTO leave, Func<string, Task>? approve = null,
        Func<int, int, Task<List<NgayLichNghiPhepDTO>>>? calendar = null)
    {
        Text = approve is null ? "Chi tiết đơn nghỉ phép" : "Duyệt đơn nghỉ phép";
        ClientSize = new Size(550, approve is null ? 370 : 510);
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(460, 350);
        BackColor = HrmTheme.Surface;
        Font = new Font("Segoe UI", 10);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(20, 16, 20, 12), ColumnCount = 1
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(content);

        var state = AddLabel(leave.TrangThai, HrmTheme.Navy);
        state.Font = new Font("Segoe UI Semibold", 13);
        if (!string.IsNullOrWhiteSpace(leave.TenNhanVien))
            AddLabel(string.Join(" · ", new[] { leave.TenNhanVien, leave.MaNV }.Where(value => !string.IsNullOrWhiteSpace(value))), HrmTheme.Navy);
        AddLabel($"{leave.NgayBatDau:dd/MM/yyyy} – {leave.NgayKetThuc:dd/MM/yyyy} · {leave.SoNgayNghi:0.##} ngày làm việc", HrmTheme.Navy);
        AddLabel(string.IsNullOrWhiteSpace(leave.TenLoaiPhep) ? "Nghỉ phép" : leave.TenLoaiPhep, HrmTheme.Muted);
        AddNote("Lý do xin nghỉ", leave.LyDo);
        if (!string.IsNullOrWhiteSpace(leave.PhanHoi))
            AddNote(leave.TrangThai == DonNghiPhepTrangThai.DaHuy ? "Lý do hủy" : "Phản hồi duyệt", leave.PhanHoi);

        var close = new Button { Text = "Đóng", Size = new Size(82, 34), DialogResult = DialogResult.Cancel };
        HrmTheme.StyleButton(close);
        CancelButton = close;
        var actions = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        actions.Controls.Add(close);
        if (calendar is not null && approve is null)
        {
            var openCalendar = new Button { Text = "Xem lịch ngày nghỉ", Size = new Size(156, 34) };
            HrmTheme.StyleButton(openCalendar);
            openCalendar.Click += (_, _) =>
            {
                using var dialog = new frmLichDonNghiPhep(leave, calendar);
                dialog.ShowDialog(this);
            };
            actions.Controls.Add(openCalendar);
        }
        if (approve is not null)
        {
            AddLabel("Lý do duyệt", HrmTheme.Navy);
            var reason = new TextBox
            {
                AccessibleName = "Lý do duyệt", Dock = DockStyle.Fill, Height = 74, Multiline = true,
                MaxLength = 500, ScrollBars = ScrollBars.Vertical, Margin = new Padding(0, 0, 0, 8)
            };
            content.Controls.Add(reason);
            var notice = AddLabel("Nhập lý do để xác nhận duyệt.", HrmTheme.Muted);
            notice.AccessibleName = "Trạng thái duyệt";
            var confirm = new Button { Text = "Xác nhận duyệt", Size = new Size(132, 34), Enabled = false };
            HrmTheme.StyleButton(confirm, primary: true);
            actions.Controls.Add(confirm);
            reason.TextChanged += (_, _) => confirm.Enabled = !string.IsNullOrWhiteSpace(reason.Text);
            var submitting = false;
            FormClosing += (_, args) => args.Cancel = submitting;
            confirm.Click += async (_, _) =>
            {
                if (submitting || Approved || string.IsNullOrWhiteSpace(reason.Text)) return;
                submitting = true;
                confirm.Enabled = close.Enabled = reason.Enabled = false;
                notice.Text = "Đang gửi quyết định…";
                try
                {
                    await approve(reason.Text.Trim());
                    Approved = true;
                    state.Text = DonNghiPhepTrangThai.DaDuyet;
                    notice.Text = "Đã duyệt đơn.";
                }
                catch (Exception ex) { notice.Text = ex.Message; }
                finally
                {
                    submitting = false;
                    close.Enabled = true;
                    confirm.Enabled = reason.Enabled = !Approved;
                }
            };
        }
        content.Controls.Add(actions);

        Label AddLabel(string value, Color color)
        {
            var label = new Label { Text = value, ForeColor = color, AutoSize = true, MaximumSize = new Size(400, 0),
                Margin = new Padding(0, 0, 0, 7) };
            content.Controls.Add(label);
            return label;
        }

        void AddNote(string label, string value)
        {
            AddLabel(label, HrmTheme.Navy);
            content.Controls.Add(new TextBox
            {
                AccessibleName = label, Text = string.IsNullOrWhiteSpace(value) ? "—" : value,
                ReadOnly = true, Multiline = true, Dock = DockStyle.Fill, Height = 62,
                ScrollBars = ScrollBars.Vertical, Margin = new Padding(0, 0, 0, 10), BackColor = HrmTheme.Surface
            });
        }
    }
}
