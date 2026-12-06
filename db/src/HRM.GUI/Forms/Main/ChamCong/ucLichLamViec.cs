using System.Globalization;
using System.Text.Json;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;

namespace HRM.GUI.Forms.Main.ChamCong;

internal sealed class ucLichLamViec : UserControl
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private readonly ApiWorkCalendar _api;
    private readonly DateTimePicker _month = new() { AccessibleName = "Tháng áp dụng", Format = DateTimePickerFormat.Custom,
        CustomFormat = "MM/yyyy", ShowUpDown = true, Width = 118, Margin = new Padding(6, 4, 10, 0),
        MinDate = new DateTime(1900, 1, 1), MaxDate = new DateTime(9998, 12, 31) };
    private readonly Button _apply = HrmTheme.RegisterAction("Xem lịch", 91, primary: true);
    private readonly Button _create = HrmTheme.RegisterAction("Tạo phiên bản lịch", 143);
    private readonly Label _status = new() { Dock = DockStyle.Top, Height = 41, ForeColor = HrmTheme.Navy,
        TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Trạng thái lịch làm việc" };
    private readonly DataGridView _grid = CreateDaysGrid("dgvLichLamViec");
    private DateOnly? _businessDate;
    private bool _busy;

    internal ucLichLamViec(ApiWorkCalendar api, bool canManage)
    {
        _api = api;
        Dock = DockStyle.Fill;
        BackColor = HrmTheme.Canvas;
        var title = UIHelper.CreateModuleTitleLabel("Lịch làm việc", new Point(20, 13));
        var toolbar = new FlowLayoutPanel { BackColor = HrmTheme.Surface, Padding = new Padding(10, 6, 0, 0),
            Location = new Point(20, 53), Size = new Size(Math.Max(0, Width - 40), 46), WrapContents = false,
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        var label = new Label { Text = "Tháng áp dụng", AutoSize = true, ForeColor = HrmTheme.Muted, Margin = new Padding(0, 7, 0, 0) };
        _create.Visible = canManage;
        toolbar.Controls.AddRange([label, _month, _apply, _create]);
        var table = new Panel { BackColor = HrmTheme.Surface, Padding = new Padding(8, 0, 8, 8),
            Bounds = new Rectangle(20, toolbar.Bottom + 12, Math.Max(0, Width - 40), Math.Max(0, Height - toolbar.Bottom - 28)),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        table.Controls.AddRange([_grid, _status]);
        Controls.AddRange([title, toolbar, table]);
        Load += async (_, _) => await RefreshAsync();
        _apply.Click += async (_, _) => await RefreshAsync();
        _create.Enabled = false;
        _create.Click += async (_, _) => await CreateVersionAsync();
    }

    internal static DataGridView CreateDaysGrid(string name, bool showVersion = true)
    {
        var grid = UIHelper.CreateStyledDataGridView(name);
        grid.Dock = DockStyle.Fill;
        grid.AutoGenerateColumns = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.MultiSelect = false;
        AddColumn(nameof(ApiWorkCalendar.Day.Date), "Ngày", 100, "dd/MM/yyyy");
        AddColumn(nameof(ApiWorkCalendar.Day.Shift), "Ca theo lịch", 113);
        AddColumn(nameof(ApiWorkCalendar.Day.StandardMinutes), "Phút chuẩn", 109, "#,0.##");
        AddColumn(nameof(ApiWorkCalendar.Day.Status), "Loại ngày", 115);
        if (showVersion) AddColumn(nameof(ApiWorkCalendar.Day.Version), "Phiên bản lịch", 145);
        return grid;

        void AddColumn(string property, string label, float size, string? format = null)
        {
            var column = new DataGridViewTextBoxColumn { DataPropertyName = property, HeaderText = label,
                FillWeight = size, MinimumWidth = 76, SortMode = DataGridViewColumnSortMode.NotSortable };
            column.DefaultCellStyle.Format = format ?? "";
            column.DefaultCellStyle.FormatProvider = Vietnamese;
            grid.Columns.Add(column);
        }
    }

    private async Task CreateVersionAsync()
    {
        if (_busy || _businessDate is not { } today || !_create.Visible) return;
        var template = (_grid.CurrentRow?.DataBoundItem as ApiWorkCalendar.Day)?.Definition;
        using var dialog = new frmTaoPhienBanLich(_api, today, template);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SavedVersion is not { } created || IsDisposed) return;
        _month.Value = created.EffectiveFrom.ToDateTime(TimeOnly.MinValue);
        await RefreshAsync($"Đã tạo phiên bản áp dụng từ {created.EffectiveFrom:dd/MM/yyyy}.");
    }

    private async Task RefreshAsync(string? notice = null)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        _apply.Enabled = _month.Enabled = _create.Enabled = false;
        _grid.DataSource = null;
        _status.Text = "Đang tải lịch làm việc…";
        try
        {
            if (_businessDate is null)
            {
                var now = await _api.TodayAsync();
                if (IsDisposed) return;
                _businessDate = now.BusinessDate;
                _month.Value = now.BusinessDate.ToDateTime(TimeOnly.MinValue);
            }
            var result = await _api.MonthAsync(_month.Value.Year, _month.Value.Month);
            if (IsDisposed) return;
            _grid.DataSource = result.Days;
            _status.Text = notice ?? $"{result.StandardDays} ngày làm việc · {result.StandardMinutes.ToString("#,0.##", Vietnamese)} phút tiêu chuẩn"
                + $" · Ngày nghiệp vụ {_businessDate:dd/MM/yyyy}";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            if (!IsDisposed)
                _status.Text = ex is HttpRequestException { StatusCode: not null } http
                    ? http.Message : "Không tải được lịch làm việc. Chọn Xem lịch để thử lại.";
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                _apply.Enabled = _month.Enabled = true;
                _create.Enabled = _businessDate.HasValue;
            }
        }
    }
}
