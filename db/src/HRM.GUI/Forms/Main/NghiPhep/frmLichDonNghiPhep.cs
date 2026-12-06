using HRM.Common.DTOs;
using HRM.GUI.Helpers;

namespace HRM.GUI.Forms.Main.NghiPhep;

internal sealed class frmLichDonNghiPhep : Form
{
    public frmLichDonNghiPhep(DonNghiPhepDTO leave, Func<int, int, Task<List<NgayLichNghiPhepDTO>>> loadDays)
    {
        var start = DateOnly.FromDateTime(leave.NgayBatDau);
        var end = DateOnly.FromDateTime(leave.NgayKetThuc);
        var firstMonth = new DateOnly(start.Year, start.Month, 1);
        var lastMonth = new DateOnly(end.Year, end.Month, 1);
        var month = firstMonth;

        Text = "Lịch ngày nghỉ";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(525, 485);
        MinimumSize = new Size(435, 400);
        Font = new Font("Segoe UI", 10);
        BackColor = HrmTheme.Surface;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4,
            Padding = new Padding(18, 14, 18, 12) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);
        layout.Controls.Add(new Label { Text = $"Khoảng nghỉ {start:dd/MM/yyyy} – {end:dd/MM/yyyy}",
            AutoSize = true, ForeColor = HrmTheme.Navy, Margin = new Padding(0, 2, 0, 10) });
        var previous = ActionButton("Tháng trước");
        var next = ActionButton("Tháng sau");
        var reload = ActionButton("Tải lại");
        var monthLabel = new Label { Size = new Size(88, 30), TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = HrmTheme.Navy };
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        toolbar.Controls.AddRange([previous, monthLabel, next, reload]);
        layout.Controls.Add(toolbar);

        var grid = UIHelper.CreateChamCongHistoryGrid("dgvLichDonNghiPhep");
        grid.AccessibleName = "Lịch theo đơn nghỉ phép";
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Ngày", FillWeight = 34, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Lịch làm việc", FillWeight = 66, SortMode = DataGridViewColumnSortMode.NotSortable });
        layout.Controls.Add(grid);
        var status = new Label { AutoSize = true, ForeColor = HrmTheme.Muted, MaximumSize = new Size(280, 0),
            AccessibleName = "Trạng thái lịch", Margin = new Padding(6, 6, 0, 0) };
        var close = ActionButton("Đóng");
        close.DialogResult = DialogResult.Cancel;
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        footer.Controls.AddRange([close, status]);
        layout.Controls.Add(footer);
        CancelButton = close;

        async Task LoadAsync()
        {
            monthLabel.Text = month.ToString("MM/yyyy");
            previous.Enabled = next.Enabled = reload.Enabled = false;
            grid.Rows.Clear();
            status.Text = "Đang tải lịch…";
            try
            {
                var days = await loadDays(month.Year, month.Month);
                if (IsDisposed) return;
                foreach (var day in days.Where(day => day.Ngay >= start && day.Ngay <= end))
                    grid.Rows.Add(day.Ngay.ToString("dd/MM/yyyy"), day.LaNgayLamViec ? "Ngày làm việc trong đơn" : "Ngày nghỉ trong đơn");
                status.Text = grid.Rows.Count == 0 ? "Không có ngày trong đơn ở tháng này." : "";
            }
            catch (Exception)
            {
                if (!IsDisposed) status.Text = "Không tải được lịch. Chọn Tải lại để thử lại.";
            }
            finally
            {
                if (!IsDisposed)
                {
                    previous.Enabled = month > firstMonth;
                    next.Enabled = month < lastMonth;
                    reload.Enabled = true;
                }
            }
        }

        previous.Click += async (_, _) => { month = month.AddMonths(-1); await LoadAsync(); };
        next.Click += async (_, _) => { month = month.AddMonths(1); await LoadAsync(); };
        reload.Click += async (_, _) => await LoadAsync();
        Shown += async (_, _) => await LoadAsync();
    }

    private static Button ActionButton(string title)
    {
        var button = new Button { Text = title, Size = new Size(94, 30) };
        HrmTheme.StyleButton(button);
        return button;
    }
}
