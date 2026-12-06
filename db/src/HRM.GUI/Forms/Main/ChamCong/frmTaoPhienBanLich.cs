using System.Globalization;
using System.Text.Json;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;

namespace HRM.GUI.Forms.Main.ChamCong;

internal sealed class frmTaoPhienBanLich : Form
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly DayOfWeek[] Weekdays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
        DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];
    private readonly ApiWorkCalendar _api;
    private readonly TextBox _name = new() { MaxLength = 100, AccessibleName = "Tên phiên bản", Width = 348 };
    private readonly DateTimePicker _date = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy",
        MinDate = new DateTime(1900, 1, 1), MaxDate = new DateTime(9998, 12, 31), AccessibleName = "Ngày hiệu lực", Width = 137 };
    private readonly DateTimePicker _start = TimePicker("Bắt đầu ca");
    private readonly DateTimePicker _end = TimePicker("Kết thúc ca");
    private readonly DateTimePicker _breakStart = TimePicker("Bắt đầu nghỉ");
    private readonly DateTimePicker _breakEnd = TimePicker("Kết thúc nghỉ");
    private readonly CheckedListBox _days = new() { CheckOnClick = true, MultiColumn = true, ColumnWidth = 85,
        Width = 348, Height = 62, IntegralHeight = false, AccessibleName = "Ngày làm việc trong tuần" };
    private readonly ListBox _breaks = new() { Width = 348, Height = 57, IntegralHeight = false, AccessibleName = "Giờ nghỉ đã thêm" };
    private readonly TextBox _holidays = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 50, Width = 348,
        PlaceholderText = "Ví dụ 2026-09-02", AccessibleName = "Ngày nghỉ lễ" };
    private readonly TextBox _reason = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 50, Width = 348,
        MaxLength = 500, AccessibleName = "Lý do tạo phiên bản" };
    private readonly Button _addBreak = HrmTheme.RegisterAction("Thêm giờ nghỉ", 114);
    private readonly Button _removeBreak = HrmTheme.RegisterAction("Xóa giờ nghỉ", 107);
    private readonly Button _preview = HrmTheme.RegisterAction("Xem trước", 104);
    private readonly Button _save = HrmTheme.RegisterAction("Lưu phiên bản", 115, primary: true);
    private readonly Button _close = HrmTheme.RegisterAction("Đóng", 75);
    private readonly Label _feedback = new() { Dock = DockStyle.Top, Height = 76, Padding = new Padding(8, 0, 8, 0),
        TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Kết quả xem trước lịch" };
    private readonly DataGridView _grid = ucLichLamViec.CreateDaysGrid("dgvXemTruocLich", showVersion: false);
    private readonly FlowLayoutPanel _fields = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
        AutoScroll = true, WrapContents = false };
    private ApiWorkCalendar.Draft? _previewed;
    private bool _busy;

    internal ApiWorkCalendar.Version? SavedVersion { get; private set; }

    internal frmTaoPhienBanLich(ApiWorkCalendar api, DateOnly today, ApiWorkCalendar.Definition? template)
    {
        _api = api;
        Text = "Tạo phiên bản lịch";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        ClientSize = new Size(874, 625);
        MinimumSize = new Size(795, 520);
        Padding = new Padding(16);
        BackColor = HrmTheme.Canvas;
        ForeColor = HrmTheme.Navy;
        Font = new Font("Segoe UI", 9);

        var effectiveDate = today < new DateOnly(9998, 12, 31) ? today.AddDays(1) : today;
        _date.Value = effectiveDate.ToDateTime(TimeOnly.MinValue);
        SetTime(_start, template?.ShiftStart ?? new TimeOnly(8, 30));
        SetTime(_end, template?.ShiftEnd ?? new TimeOnly(17, 30));
        var workingDays = template?.WorkingDays ?? Weekdays[..5];
        string[] weekdays = ["Thứ hai", "Thứ ba", "Thứ tư", "Thứ năm", "Thứ sáu", "Thứ bảy", "Chủ nhật"];
        for (var index = 0; index < weekdays.Length; index++)
            _days.Items.Add(weekdays[index], workingDays.Contains(Weekdays[index]));
        foreach (var rest in template?.Breaks ?? [])
            _breaks.Items.Add(new BreakOption(rest));
        SetTime(_breakStart, new TimeOnly(12, 0));
        SetTime(_breakEnd, new TimeOnly(13, 0));
        _holidays.Lines = (template?.Holidays ?? []).Select(day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray();

        _fields.Controls.AddRange([Label("Tên phiên bản"), _name, Label("Ngày hiệu lực"), _date,
            Label("Ca làm"), Row(Inline("Từ", _start), Inline("Đến", _end)),
            Label("Ngày làm việc trong tuần"), _days, Label("Giờ nghỉ trong ca"), _breaks,
            Row(Inline("Từ", _breakStart), Inline("Đến", _breakEnd)),
            Row(_addBreak, _removeBreak), Label("Ngày nghỉ lễ (YYYY-MM-DD, mỗi ngày một dòng)"), _holidays,
            Label("Lý do tạo phiên bản"), _reason]);

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 393));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var result = new Panel { Dock = DockStyle.Fill, BackColor = HrmTheme.Surface, Margin = new Padding(8, 0, 0, 0) };
        result.Controls.AddRange([_grid, _feedback]);
        content.Controls.Add(_fields, 0, 0);
        content.Controls.Add(result, 1, 0);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft,
            Height = 43, Padding = new Padding(0, 8, 0, 0), WrapContents = false };
        _close.DialogResult = DialogResult.Cancel;
        CancelButton = _close;
        footer.Controls.AddRange([_close, _save, _preview]);
        Controls.AddRange([content, footer]);

        foreach (var text in new[] { _name, _holidays, _reason }) text.TextChanged += (_, _) => ClearPreview();
        foreach (var picker in new[] { _date, _start, _end }) picker.ValueChanged += (_, _) => ClearPreview();
        _days.ItemCheck += (_, _) => ClearPreview();
        _breaks.SelectedIndexChanged += (_, _) => UpdateActions();
        _addBreak.Click += (_, _) => AddBreak();
        _removeBreak.Click += (_, _) =>
        {
            if (_breaks.SelectedIndex < 0) return;
            _breaks.Items.RemoveAt(_breaks.SelectedIndex);
            ClearPreview();
        };
        _preview.Click += async (_, _) => await RunAsync(PreviewAsync);
        _save.Click += async (_, _) => await RunAsync(SaveAsync);
        FormClosing += (_, e) => { if (_busy && SavedVersion is null) e.Cancel = true; };
        ClearPreview();
    }

    private void AddBreak()
    {
        if (_breaks.Items.Count >= 8) return;
        var start = TimeOnly.FromDateTime(_breakStart.Value);
        var end = TimeOnly.FromDateTime(_breakEnd.Value);
        if (start >= end)
        {
            _feedback.Text = "Giờ kết thúc nghỉ phải sau giờ bắt đầu nghỉ.";
            return;
        }
        _breaks.Items.Add(new BreakOption(new ApiWorkCalendar.WorkBreak(start, end)));
        ClearPreview();
    }

    private void ClearPreview()
    {
        _previewed = null;
        _grid.DataSource = null;
        _feedback.Text = "Xem trước số ngày và phút công của tháng hiệu lực. Các ngày trước ngày hiệu lực sẽ giữ lịch hiện tại.";
        UpdateActions();
    }

    private void UpdateActions()
    {
        _fields.Enabled = _preview.Enabled = _close.Enabled = !_busy;
        _save.Enabled = !_busy && _previewed is not null;
        _addBreak.Enabled = !_busy && _breaks.Items.Count < 8;
        _removeBreak.Enabled = !_busy && _breaks.SelectedIndex >= 0;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        UpdateActions();
        try { await action(); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            if (!IsDisposed)
                _feedback.Text = ex is HttpRequestException { StatusCode: not null } http
                    ? http.Message : "Không hoàn tất được thao tác. Hãy kiểm tra kết nối và thử lại.";
        }
        finally
        {
            _busy = false;
            if (!IsDisposed) UpdateActions();
        }
    }

    private async Task PreviewAsync()
    {
        _previewed = null;
        _grid.DataSource = null;
        var name = _name.Text.Trim();
        var reason = _reason.Text.Trim();
        if (name.Length == 0 || reason.Length == 0 || _days.CheckedIndices.Count == 0)
        {
            _feedback.Text = "Nhập tên phiên bản, lý do và chọn ít nhất một ngày làm việc.";
            return;
        }
        var holidays = new List<DateOnly>();
        foreach (var line in _holidays.Lines.Select(text => text.Trim()).Where(text => text.Length > 0))
        {
            if (!DateOnly.TryParseExact(line, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var holiday))
            {
                _feedback.Text = "Mỗi ngày nghỉ lễ cần đúng định dạng YYYY-MM-DD.";
                return;
            }
            holidays.Add(holiday);
        }
        var uniqueHolidays = holidays.Distinct().ToArray();
        if (uniqueHolidays.Length > 366)
        {
            _feedback.Text = "Một phiên bản hỗ trợ tối đa 366 ngày nghỉ lễ.";
            return;
        }

        var definition = new ApiWorkCalendar.Definition(name, "Asia/Ho_Chi_Minh",
            TimeOnly.FromDateTime(_start.Value), TimeOnly.FromDateTime(_end.Value),
            _breaks.Items.Cast<BreakOption>().Select(option => option.Break).ToArray(),
            _days.CheckedIndices.Cast<int>().Select(index => Weekdays[index]).ToArray(), uniqueHolidays);
        var draft = new ApiWorkCalendar.Draft(DateOnly.FromDateTime(_date.Value), definition, reason);
        _feedback.Text = "Đang tính lịch dự kiến…";
        var result = await _api.PreviewAsync(draft);
        if (IsDisposed) return;
        _grid.DataSource = result.Days;
        _feedback.Text = $"{result.StandardDays} ngày làm việc · {result.StandardMinutes.ToString("#,0.##", Vietnamese)} phút chuẩn "
            + $"nếu áp dụng lịch này cả tháng {draft.EffectiveFrom:MM/yyyy}.";
        _previewed = draft;
    }

    private async Task SaveAsync()
    {
        if (_previewed is not { } draft) return;
        _feedback.Text = "Đang lưu phiên bản lịch…";
        SavedVersion = await _api.CreateAsync(draft);
        if (!IsDisposed) DialogResult = DialogResult.OK;
    }

    private sealed record BreakOption(ApiWorkCalendar.WorkBreak Break)
    {
        public override string ToString() => $"{Break.Start:HH:mm} – {Break.End:HH:mm}";
    }

    private static DateTimePicker TimePicker(string name) => new() { AccessibleName = name, Width = 82, ShowUpDown = true,
        Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm" };
    private static void SetTime(DateTimePicker picker, TimeOnly time) => picker.Value = DateTime.Today.Add(time.ToTimeSpan());
    private static Label Label(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(3, 6, 3, 0) };
    private static FlowLayoutPanel Inline(string label, Control field) => Row(Label(label), field);
    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false, Margin = Padding.Empty };
        row.Controls.AddRange(controls);
        return row;
    }
}
