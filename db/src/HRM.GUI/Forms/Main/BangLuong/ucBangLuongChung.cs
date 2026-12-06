using System.Globalization;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;

namespace HRM.GUI.Forms.Main.BangLuong;

internal sealed class ucBangLuongChung : UserControl
{
    private enum Command { Create, Calculate, Approve, Publish, Lock }
    private sealed record CommandInput(Command Command, int Year, int Month, ApiPayrollWorkspace.Period? Period, string Reason);
    private readonly ApiPayrollWorkspace _api;
    private readonly NumericUpDown _month = new() { Minimum = 1, Maximum = 12, Value = DateTime.Today.Month,
        Width = 54, AccessibleName = "Tháng lương chung" };
    private readonly NumericUpDown _year = new() { Minimum = 2000, Maximum = 2100, Value = DateTime.Today.Year,
        Width = 70, AccessibleName = "Năm lương chung" };
    private readonly Button _reload = HrmTheme.RegisterAction("Tải kỳ lương", 105, primary: true);
    private readonly Button _next = HrmTheme.RegisterAction("", 112);
    private readonly Button _recalculate = HrmTheme.RegisterAction("Tính lại", 84);
    private readonly Button _export = HrmTheme.RegisterAction("Xuất CSV kỳ", 102);
    private readonly Button _adjustments = HrmTheme.RegisterAction("Điều chỉnh lương", 136);
    private readonly Button _salaryHistory = HrmTheme.RegisterAction("Lịch sử mức lương", 140);
    private readonly Button _detail = HrmTheme.RegisterAction("Xem phiếu lương", 132);
    private readonly DataGridView _grid = UIHelper.CreateStyledDataGridView("dgvBangLuongChung");
    private readonly Label _status = new() { Dock = DockStyle.Top, Height = 43, TextAlign = ContentAlignment.MiddleLeft,
        AutoEllipsis = true, ForeColor = HrmTheme.Navy, AccessibleName = "Trạng thái kỳ lương chung" };
    private readonly Label _title = UIHelper.CreateModuleTitleLabel("Bảng lương dùng chung", new Point(20, 13));
    private ApiPayrollWorkspace.Access? _access;
    private ApiPayrollWorkspace.Period? _period;
    private Command? _nextCommand;
    private CommandInput? _lastCommand;
    private string? _lastKey;
    private bool _busy;
    private bool _loaded;

    internal bool OwnOnly { get; }

    public ucBangLuongChung(HrmApiSession session) : this(session, ownOnly: false) { }

    internal ucBangLuongChung(HrmApiSession session, bool ownOnly)
    {
        _api = new(session);
        OwnOnly = ownOnly;
        Dock = DockStyle.Fill;
        BackColor = HrmTheme.Canvas;

        var toolbar = HrmTheme.CreateRegisterToolbar(this,
            [FilterLabel("Tháng"), _month, FilterLabel("Năm"), _year, _reload],
            [_next, _recalculate, _export, _adjustments, _salaryHistory, _detail]);
        var table = new Panel { BackColor = HrmTheme.Surface,
            Bounds = new Rectangle(20, toolbar.Bottom + 12, Math.Max(0, Width - 40), Math.Max(0, Height - toolbar.Bottom - 30)),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        _grid.Dock = DockStyle.Fill;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.MultiSelect = false;
        _grid.ReadOnly = true;
        table.Controls.AddRange([_grid, _status]);
        Controls.AddRange([_title, toolbar, table]);

        _reload.Click += async (_, _) => await RunAsync(RefreshAsync);
        _next.Click += async (_, _) => { if (_nextCommand is { } command) await SubmitAsync(command); };
        _recalculate.Click += async (_, _) => await SubmitAsync(Command.Calculate);
        _export.Click += async (_, _) => await RunAsync(ExportAsync);
        _adjustments.Click += async (_, _) => await RunAsync(ShowAdjustmentsAsync);
        _salaryHistory.Click += async (_, _) => await RunAsync(ShowSalaryHistoryAsync);
        _detail.Click += async (_, _) => await RunAsync(ShowOwnDetailAsync);
        _grid.SelectionChanged += (_, _) => UpdateActions();
        _month.ValueChanged += (_, _) => ClearSelection();
        _year.ValueChanged += (_, _) => ClearSelection();
        Load += async (_, _) => await RunAsync(RefreshAsync);
        UpdateActions();
    }

    private static Label FilterLabel(string label) => new() { Text = label, AutoSize = true,
        Margin = new Padding(2, 7, 3, 0), ForeColor = HrmTheme.Muted };

    private bool IsManagement => !OwnOnly && _access?.Can("read_all") == true;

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
            {
                var message = ex is HttpRequestException and { } http && http.StatusCode.HasValue
                    ? http.Message
                    : "Không hoàn tất thao tác bảng lương. Kiểm tra kết nối và thử lại.";
                _status.Text = message;
            }
        }
        finally
        {
            _busy = false;
            if (!IsDisposed) UpdateActions();
        }
    }

    private void ClearSelection()
    {
        _loaded = false;
        _period = null;
        _grid.DataSource = null;
        _status.Text = "Chọn Tải kỳ lương để xem dữ liệu của tháng đã chọn.";
        UpdateActions();
    }

    private async Task RefreshAsync()
    {
        _loaded = false;
        _period = null;
        _grid.DataSource = null;
        _status.Text = "Đang tải bảng lương…";
        _access ??= await _api.AccessAsync();
        if (IsDisposed) return;
        if (!IsManagement)
        {
            if (!_access.Can("read_own"))
            {
                _status.Text = "Bạn chưa có quyền xem phiếu lương.";
                return;
            }
            var slips = await _api.OwnSlipsAsync();
            if (IsDisposed) return;
            _grid.Columns.Clear();
            AddColumn("PeriodCode", "Kỳ lương");
            AddColumn("PublishedLocal", "Ngày công bố", "dd/MM/yyyy HH:mm");
            AddColumn("Amount", "Thực nhận (đ)", "#,0.##");
            AddColumn("StateLabel", "Trạng thái");
            _grid.DataSource = slips;
            _status.Text = slips.Count == 0 ? "Chưa có phiếu lương." : $"{slips.Count} phiếu lương có thể tra cứu.";
            _loaded = true;
            return;
        }

        var period = await _api.FindAsync((int)_year.Value, (int)_month.Value);
        var rows = period is null ? [] : await LoadRowsAsync(period);
        if (IsDisposed) return;
        _period = period;
        _grid.Columns.Clear();
        AddColumn("Code", "Mã nhân viên");
        AddColumn("Employee", "Nhân viên", weight: 160);
        AddColumn("Gross", "Thu nhập (đ)", "#,0.##");
        AddColumn("Net", "Thực nhận (đ)", "#,0.##");
        AddColumn("Note", "Kiểm tra", weight: 145);
        _grid.DataSource = rows;
        _status.Text = period is null ? "Chưa có kỳ lương dùng chung cho tháng đã chọn." :
            $"{period.PeriodCode}  ·  {StatusName(period.Status)}  ·  {rows.Count} nhân viên";
        _loaded = true;
    }

    private sealed record PayrollRow(string Code, string Employee, decimal? Gross, decimal Net, string Note);

    private async Task<List<PayrollRow>> LoadRowsAsync(ApiPayrollWorkspace.Period period)
    {
        if (period.RunVersion > 0)
        {
            var batch = await _api.SnapshotAsync(period);
            var people = await LoadPeopleAsync(batch.Snapshots.Select(row => row.EmployeeId));
            return batch.Snapshots.Select(row => MakeRow(row.EmployeeId, row.Output.Gross, row.Output.Net,
                row.Output.BlockingReasons.Length > 0 ? "Cần xử lý trước khi duyệt" : "", people))
                .OrderBy(row => row.Employee).ToList();
        }
        if (period.Status == "Draft") return [];
        var slips = await _api.PeriodSlipsAsync(period.Id);
        var labels = await LoadPeopleAsync(slips.Select(row => row.EmployeeId));
        return slips.Select(row => MakeRow(row.EmployeeId, null, row.Amount, "", labels))
            .OrderBy(row => row.Employee).ToList();
    }

    private async Task<Dictionary<Guid, ApiPayrollWorkspace.Employee>> LoadPeopleAsync(IEnumerable<Guid> ids)
    {
        try { return await _api.EmployeesAsync(ids); }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Forbidden) { return []; }
    }

    private static PayrollRow MakeRow(Guid id, decimal? gross, decimal net, string note,
        Dictionary<Guid, ApiPayrollWorkspace.Employee> people)
    {
        var person = people.GetValueOrDefault(id);
        return new(person?.EmployeeCode ?? id.ToString(), person?.FullName ?? "—", gross, net, note);
    }

    private void AddColumn(string property, string title, string? format = null, float weight = 100)
    {
        _grid.AutoGenerateColumns = false;
        var column = new DataGridViewTextBoxColumn { DataPropertyName = property, HeaderText = title, FillWeight = weight };
        if (format is not null)
        {
            column.DefaultCellStyle.Format = format;
            column.DefaultCellStyle.FormatProvider = CultureInfo.GetCultureInfo("vi-VN");
        }
        _grid.Columns.Add(column);
    }

    private void UpdateActions()
    {
        var manage = IsManagement;
        var mayCalculate = _access?.Can("calculate") == true;
        var mayPublish = _access?.Can("publish") == true;
        var otherCalculator = _period?.CalculatedBy is { } calculator && calculator != _access?.Id;
        _nextCommand = _period?.Status switch
        {
            null when mayCalculate => Command.Create,
            "Draft" when mayCalculate => Command.Calculate,
            "Calculated" when otherCalculator && _access?.Can("approve") == true => Command.Approve,
            "Approved" when otherCalculator && mayPublish => Command.Publish,
            "Published" when mayPublish => Command.Lock,
            _ => null
        };
        _title.Text = OwnOnly || (_access is not null && !manage) ? "Phiếu lương của tôi" : "Bảng lương dùng chung";
        foreach (Control control in _month.Parent!.Controls)
            if (control != _reload) control.Visible = !OwnOnly && (_access is null || manage);
        _reload.Text = manage ? "Tải kỳ lương" : "Tải lại";
        _reload.Enabled = !_busy;
        _month.Enabled = _year.Enabled = !_busy;
        _next.Visible = manage && _loaded && _nextCommand.HasValue;
        _next.Text = _nextCommand is { } command ? CommandName(command) : "";
        _recalculate.Visible = manage && _loaded && mayCalculate && _period?.Status is "Calculated" or "Approved";
        _export.Visible = manage && _loaded && _access?.Can("export") == true && _period?.Status is "Published" or "Locked";
        _adjustments.Visible = manage && _loaded && _period is not null;
        _salaryHistory.Visible = manage && _access?.Can("history_manage") == true;
        _detail.Visible = !manage && _loaded && _grid.CurrentRow?.DataBoundItem is ApiPayrollWorkspace.Slip;
        _next.Enabled = _recalculate.Enabled = _export.Enabled = _adjustments.Enabled = _salaryHistory.Enabled = _detail.Enabled = !_busy;
    }

    private async Task SubmitAsync(Command command)
    {
        if (_busy || !_loaded) return;
        using var dialog = new Form { Text = CommandName(command), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false,
            ClientSize = new Size(440, 170), BackColor = HrmTheme.Surface, Font = Font };
        var label = new Label { Text = "Lý do thực hiện (10–500 ký tự)", Location = new Point(16, 14), AutoSize = true };
        var reason = new TextBox { AccessibleName = "Lý do thực hiện", Location = new Point(16, 40), Size = new Size(408, 65),
            Multiline = true, MaxLength = 500, Text = _lastCommand?.Command == command ? _lastCommand.Reason : "" };
        var ok = HrmTheme.RegisterAction("Xác nhận", 94, primary: true);
        var cancel = HrmTheme.RegisterAction("Hủy", 75);
        ok.Location = new Point(248, 120);
        cancel.Location = new Point(349, 120);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        ok.Enabled = reason.Text.Trim().Length >= 10;
        reason.TextChanged += (_, _) => ok.Enabled = reason.Text.Trim().Length >= 10;
        dialog.Controls.AddRange([label, reason, ok, cancel]);
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var input = new CommandInput(command, (int)_year.Value, (int)_month.Value, _period, reason.Text.Trim());
        if (_lastCommand != input) _lastKey = Guid.NewGuid().ToString();
        _lastCommand = input;

        await RunAsync(async () =>
        {
            if (command == Command.Create) await _api.CreateAsync(input.Year, input.Month, input.Reason, _lastKey!);
            else await _api.ExecuteAsync(input.Period!, command.ToString().ToLowerInvariant(), input.Reason, _lastKey!);
            _lastCommand = null;
            _lastKey = null;
            if (!IsDisposed) await RefreshAsync();
        });
    }

    private async Task ExportAsync()
    {
        if (_period is not { } period) return;
        using var dialog = new SaveFileDialog { Filter = "Tệp CSV (*.csv)|*.csv",
            FileName = $"bang-luong-{period.PeriodCode}.csv", AddExtension = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var bytes = await _api.ExportAsync(period.Id);
        if (IsDisposed) return;
        await File.WriteAllBytesAsync(dialog.FileName, bytes);
        if (!IsDisposed) _status.Text = $"Đã lưu bảng lương kỳ {period.PeriodCode}.";
    }

    private async Task ShowAdjustmentsAsync()
    {
        if (_period is not { } period) return;
        using var dialog = new frmDieuChinhLuong(_api, period);
        dialog.ShowDialog(this);
        if (!dialog.Changed || IsDisposed) return;
        await RefreshAsync();
        if (!IsDisposed && _period?.Status is "Calculated" or "Approved")
            _status.Text = $"{_period.PeriodCode} · Đã đổi khoản điều chỉnh. Hãy tính lại kỳ lương.";
    }

    private async Task ShowSalaryHistoryAsync()
    {
        using var dialog = new frmLichSuMucLuong(_api);
        dialog.ShowDialog(this);
        if (!dialog.Changed || IsDisposed) return;
        await RefreshAsync();
        if (!IsDisposed && _period?.Status is "Calculated" or "Approved")
            _status.Text = $"{_period.PeriodCode} · Nếu ngày hiệu lực thuộc kỳ này, hãy tính lại trước khi duyệt.";
    }

    private async Task ShowOwnDetailAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not ApiPayrollWorkspace.Slip slip) return;
        var detail = await _api.OwnDetailAsync(slip.Id);
        if (IsDisposed) return;
        using var dialog = new Form { Text = $"Phiếu lương kỳ {detail.PeriodCode}", StartPosition = FormStartPosition.CenterParent,
            ShowInTaskbar = false, MinimizeBox = false, ClientSize = new Size(620, 500),
            MinimumSize = new Size(490, 350), BackColor = HrmTheme.Canvas, Padding = new Padding(16) };
        var culture = CultureInfo.GetCultureInfo("vi-VN");
        var state = StatusName(detail.PeriodStatus);
        var publication = detail.PublishedAtUtc is { } date ? $" · {date.ToLocalTime():dd/MM/yyyy}" : "";
        var heading = new Label { Dock = DockStyle.Top, Height = 44, ForeColor = HrmTheme.Navy,
            TextAlign = ContentAlignment.MiddleLeft, Text = $"Kỳ lương {detail.PeriodCode} · {state}{publication}" };
        var metrics = HrmTheme.CreateMetrics(["Tổng thu nhập (đ)", "Thực nhận (đ)"], out var values);
        metrics.Dock = DockStyle.Top;
        metrics.Height = 76;
        values[0].Text = detail.Calculation.Gross.ToString("#,0.##", culture);
        values[1].Text = detail.Calculation.Net.ToString("#,0.##", culture);
        var lines = UIHelper.CreateStyledDataGridView("dgvChiTietPhieuLuong");
        lines.Dock = DockStyle.Fill;
        lines.AutoGenerateColumns = false;
        lines.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        lines.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Label", HeaderText = "Khoản thu nhập và khấu trừ", FillWeight = 170 });
        lines.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Amount", HeaderText = "Số tiền (đ)",
            DefaultCellStyle = new DataGridViewCellStyle { Format = "#,0.##", FormatProvider = culture,
                Alignment = DataGridViewContentAlignment.MiddleRight } });
        lines.DataSource = detail.Calculation.Lines.Select(line => new { Label = LineName(line.Code), line.Amount }).ToList();
        var foot = new Panel { Dock = DockStyle.Bottom, Height = 78 };
        var note = new Label { Dock = DockStyle.Fill, Text = detail.Notice, ForeColor = HrmTheme.Muted,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 4, 12, 0) };
        var close = HrmTheme.RegisterAction("Đóng", 80);
        close.Dock = DockStyle.Right;
        close.DialogResult = DialogResult.OK;
        foot.Controls.AddRange([note, close]);
        dialog.CancelButton = close;
        dialog.Controls.AddRange([lines, foot, metrics, heading]);
        dialog.ShowDialog(this);
    }

    private static string LineName(string code) => code switch
    {
        "StandardPay" => "Lương theo công",
        "OvertimePay" => "Tiền làm thêm",
        "Allowance" => "Phụ cấp",
        "Bonus" => "Thưởng",
        "OtherDeduction" => "Khấu trừ khác",
        "DemoInsurance" => "Bảo hiểm",
        "DemoTax" => "Thuế thu nhập cá nhân",
        "RoundingAdjustment" => "Điều chỉnh làm tròn",
        "LegacyGrossAdjustment" => "Điều chỉnh thu nhập từ Windows",
        "LegacyNetAdjustment" => "Điều chỉnh thực nhận từ Windows",
        _ => code
    };

    private static string CommandName(Command command) => command switch
    {
        Command.Create => "Tạo kỳ lương",
        Command.Calculate => "Tính lương",
        Command.Approve => "Duyệt kỳ",
        Command.Publish => "Công bố",
        Command.Lock => "Khóa kỳ",
        _ => command.ToString()
    };

    private static string StatusName(string status) => status switch
    {
        "Draft" => "Bản nháp",
        "Calculated" => "Đã tính",
        "Approved" => "Đã duyệt",
        "Published" => "Đã công bố",
        "Locked" => "Đã khóa",
        _ => status
    };
}
