using System.Globalization;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;
using ArchiveFilter = HRM.GUI.Integration.ApiPayrollWorkspace.ArchiveFilter;
using ArchiveRow = HRM.GUI.Integration.ApiPayrollWorkspace.ArchiveRow;

namespace HRM.GUI.Forms.Main.BangLuong;

internal sealed class ucLichSuLuongWindows : UserControl
{
    private const int PageSize = 20;
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private readonly ApiPayrollWorkspace _api;
    private readonly DateTimePicker _period = new() { AccessibleName = "Kỳ lương lịch sử", Width = 126, ShowCheckBox = true,
        Format = DateTimePickerFormat.Custom, CustomFormat = "MM/yyyy", Checked = false,
        MinDate = new DateTime(2000, 1, 1), MaxDate = new DateTime(2100, 12, 31), Margin = new Padding(3, 4, 12, 0) };
    private readonly TextBox _search = new() { AccessibleName = "Tìm nhân viên trong lịch sử lương",
        PlaceholderText = "Tên hoặc mã nhân viên", Width = 174, MaxLength = 150, Margin = new Padding(0, 4, 8, 0) };
    private readonly Button _apply = HrmTheme.RegisterAction("Áp dụng", 82, primary: true);
    private readonly Button _export = HrmTheme.RegisterAction("Xuất CSV", 88, visible: false);
    private readonly Button _detail = HrmTheme.RegisterAction("Xem chi tiết", 103);
    private readonly Button _previous = HrmTheme.RegisterAction("Trang trước", 100);
    private readonly Button _next = HrmTheme.RegisterAction("Trang sau", 88);
    private readonly Label _status = new() { Dock = DockStyle.Top, Height = 39, ForeColor = HrmTheme.Navy,
        TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Trạng thái lịch sử lương" };
    private readonly DataGridView _grid = UIHelper.CreateStyledDataGridView("dgvLichSuLuongWindows");
    private ApiPayrollWorkspace.Access? _access;
    private ArchiveFilter _filter = new(null, null, "");
    private long _total;
    private int _page = 1;
    private bool _busy;

    internal ucLichSuLuongWindows(ApiPayrollWorkspace api, bool canReadTeam)
    {
        _api = api;
        Dock = DockStyle.Fill;
        BackColor = HrmTheme.Canvas;
        var title = UIHelper.CreateModuleTitleLabel("Lịch sử lương Windows", new Point(20, 13));
        var periodLabel = new Label { Text = "Lọc theo kỳ", AutoSize = true, ForeColor = HrmTheme.Muted,
            Margin = new Padding(0, 8, 3, 0) };
        Control[] filters = canReadTeam ? [periodLabel, _period, _search, _apply] : [periodLabel, _period, _apply];
        var toolbar = HrmTheme.CreateRegisterToolbar(this, filters, [_detail, _export, _previous, _next]);
        var table = new Panel { BackColor = HrmTheme.Surface, Padding = new Padding(8, 0, 8, 8),
            Bounds = new Rectangle(20, toolbar.Bottom + 12, Math.Max(0, Width - 40), Math.Max(0, Height - toolbar.Bottom - 28)),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };

        _grid.AutoGenerateColumns = false;
        _grid.Dock = DockStyle.Fill;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.MultiSelect = false;
        Column(nameof(ArchiveRow.EmployeeCode), "Mã NV", 72);
        Column(nameof(ArchiveRow.EmployeeName), "Nhân viên", 135);
        Column(nameof(ArchiveRow.Period), "Kỳ lương", 78);
        Column(nameof(ArchiveRow.Gross), "Thu nhập", 88, money: true);
        Column(nameof(ArchiveRow.Deductions), "Khấu trừ", 85, money: true);
        Column(nameof(ArchiveRow.Net), "Thực nhận", 91, money: true);
        Column(nameof(ArchiveRow.Status), "Trạng thái", 90);
        table.Controls.AddRange([_grid, _status]);
        Controls.AddRange([title, toolbar, table]);
        Load += async (_, _) => await RunAsync(() => LoadPageAsync(1, _filter));
        _apply.Click += async (_, _) => await RunAsync(() => LoadPageAsync(1, ReadFilters()));
        _previous.Click += async (_, _) => await RunAsync(() => LoadPageAsync(_page - 1, _filter));
        _next.Click += async (_, _) => await RunAsync(() => LoadPageAsync(_page + 1, _filter));
        _export.Click += async (_, _) => await RunAsync(ExportAsync);
        _detail.Click += (_, _) => ShowDetail();
        _grid.SelectionChanged += (_, _) => UpdateActions();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) ShowDetail(); };
        _search.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            _apply.PerformClick();
        };
        UpdateActions();
    }

    private ArchiveRow? Selected => _grid.CurrentRow?.DataBoundItem as ArchiveRow;
    private bool CanExport => _access is { } access && (access.Can("read_all")
        ? access.Can("export") : access.Can("read_own"));

    private ArchiveFilter ReadFilters() => new(_period.Checked ? _period.Value.Year : null,
        _period.Checked ? _period.Value.Month : null, _search.Text.Trim());

    private void Column(string property, string label, float weight, bool money = false)
    {
        var column = new DataGridViewTextBoxColumn { DataPropertyName = property, HeaderText = label,
            FillWeight = weight, MinimumWidth = 66, SortMode = DataGridViewColumnSortMode.NotSortable };
        if (money)
        {
            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            column.DefaultCellStyle.Format = "#,0.##";
            column.DefaultCellStyle.FormatProvider = Vietnamese;
            column.DefaultCellStyle.NullValue = "—";
        }
        _grid.Columns.Add(column);
    }

    private async Task LoadPageAsync(int page, ArchiveFilter filter)
    {
        _status.Text = "Đang tải lịch sử lương…";
        _total = 0;
        _grid.DataSource = null;
        _access ??= await _api.AccessAsync();
        if (IsDisposed) return;
        var result = await _api.ArchiveAsync(filter, page, PageSize);
        if (IsDisposed) return;
        _filter = filter;
        _page = page;
        _total = result.TotalCount;
        _grid.DataSource = result.Items;
        var pages = Math.Max(1, (long)Math.Ceiling(_total / (decimal)PageSize));
        _status.Text = _total == 0 ? "Chưa có bản ghi lương phù hợp." : $"Trang {_page}/{pages} · {_total} bản ghi";
    }

    private void UpdateActions()
    {
        if (IsDisposed) return;
        _apply.Enabled = _period.Enabled = _search.Enabled = !_busy;
        _previous.Enabled = !_busy && _page > 1 && _total > 0;
        _next.Enabled = !_busy && _page * (long)PageSize < _total;
        _detail.Enabled = !_busy && Selected is not null;
        _export.Visible = CanExport;
        _export.Enabled = !_busy && _total > 0;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        UpdateActions();
        try { await action(); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException
            or System.Text.Json.JsonException or IOException or UnauthorizedAccessException)
        {
            if (!IsDisposed)
                _status.Text = ex is HttpRequestException { StatusCode: not null } http
                    ? http.Message : "Không tải hoặc lưu được lịch sử lương. Hãy thử lại.";
        }
        finally
        {
            _busy = false;
            UpdateActions();
        }
    }

    private async Task ExportAsync()
    {
        if (!CanExport || _total == 0) return;
        var suffix = _filter.Year.HasValue ? $"-{_filter.Year:D4}-{_filter.Month:D2}" : "";
        using var dialog = new SaveFileDialog { Filter = "Tệp CSV (*.csv)|*.csv", AddExtension = true,
            FileName = $"lich-su-luong-windows{suffix}.csv" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        await SaveArchiveFileAsync(dialog.FileName);
    }

    private async Task SaveArchiveFileAsync(string path)
    {
        var bytes = await _api.ExportArchiveAsync(_filter);
        if (IsDisposed) return;
        await File.WriteAllBytesAsync(path, bytes);
        if (!IsDisposed) _status.Text = "Đã lưu CSV lịch sử lương theo bộ lọc đang áp dụng.";
    }

    private void ShowDetail()
    {
        if (_busy || Selected is not { } row) return;
        using var dialog = new Form { Text = "Chi tiết lịch sử lương", StartPosition = FormStartPosition.CenterParent,
            ShowInTaskbar = false, MinimizeBox = false, ClientSize = new Size(550, 560),
            MinimumSize = new Size(440, 390), BackColor = HrmTheme.Canvas, Padding = new Padding(16) };
        var grid = UIHelper.CreateStyledDataGridView("dgvChiTietLichSuLuongWindows");
        grid.Dock = DockStyle.Fill;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.Columns.Add("label", "Khoản mục");
        grid.Columns.Add("value", "Giá trị");
        grid.Rows.Add("Nhân viên", $"{row.EmployeeName} · {row.EmployeeCode}");
        grid.Rows.Add("Kỳ lương", row.Period);
        grid.Rows.Add("Trạng thái", row.Status);
        grid.Rows.Add("Ngày tính", row.CalculatedAt.ToString("dd/MM/yyyy", Vietnamese));
        grid.Rows.Add("Lương cơ bản", Money(row.BaseSalary));
        grid.Rows.Add("Ngày làm việc", row.WorkDays.ToString(Vietnamese));
        grid.Rows.Add("Giờ làm thêm", row.OvertimeHours.ToString("#,0.##", Vietnamese));
        grid.Rows.Add("Tiền làm thêm", Money(row.OvertimePay));
        grid.Rows.Add("Phụ cấp", Money(row.Allowances));
        grid.Rows.Add("Thưởng", Money(row.Bonus));
        grid.Rows.Add("Phạt", Money(row.Penalty));
        grid.Rows.Add("BHXH", Money(row.SocialInsurance));
        grid.Rows.Add("BHYT", Money(row.HealthInsurance));
        grid.Rows.Add("BHTN", Money(row.UnemploymentInsurance));
        grid.Rows.Add("Thuế TNCN", Money(row.IncomeTax));
        grid.Rows.Add("Tổng thu nhập", Money(row.Gross));
        grid.Rows.Add("Tổng khấu trừ", Money(row.Deductions));
        grid.Rows.Add("Thực nhận", Money(row.Net));
        var close = HrmTheme.RegisterAction("Đóng", 80);
        close.DialogResult = DialogResult.Cancel;
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42,
            Padding = new Padding(0, 7, 0, 0), FlowDirection = FlowDirection.RightToLeft };
        footer.Controls.Add(close);
        dialog.CancelButton = close;
        dialog.Controls.AddRange([grid, footer]);
        dialog.ShowDialog(this);
    }

    private static string Money(decimal? value) => value is { } amount ? amount.ToString("#,0.##", Vietnamese) + " đ" : "—";
}
