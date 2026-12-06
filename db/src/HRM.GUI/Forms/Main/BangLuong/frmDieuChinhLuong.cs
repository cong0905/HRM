using System.Globalization;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;

namespace HRM.GUI.Forms.Main.BangLuong;

internal sealed class frmDieuChinhLuong : Form
{
    private readonly ucDieuChinhLuong _content;
    internal bool Changed => _content.Changed;

    internal frmDieuChinhLuong(ApiPayrollWorkspace api, ApiPayrollWorkspace.Period period)
    {
        Text = $"Điều chỉnh lương kỳ {period.PeriodCode}";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        ClientSize = new Size(800, 490);
        MinimumSize = new Size(640, 380);
        _content = new ucDieuChinhLuong(api, period);
        var close = HrmTheme.RegisterAction("Đóng", 78);
        close.DialogResult = DialogResult.Cancel;
        CancelButton = close;
        var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 45, Padding = new Padding(16, 0, 0, 0) };
        actions.Controls.Add(close);
        Controls.AddRange([_content, actions]);
        FormClosing += (_, e) => e.Cancel = _content.Busy;
    }
}

internal sealed class ucDieuChinhLuong : UserControl
{
    private static readonly (string Code, string Label)[] Kinds =
    [
        ("Allowance", "Phụ cấp"), ("Bonus", "Thưởng"), ("OtherDeduction", "Phạt hoặc khấu trừ khác"),
        ("DemoInsurance", "Bảo hiểm demo"), ("DemoTax", "Thuế TNCN demo")
    ];
    private sealed record Row(ApiPayrollWorkspace.Adjustment Adjustment, string Employee)
    {
        public string Kind => KindLabel(Adjustment.Kind);
        public decimal Amount => Adjustment.Amount;
        public string Reason => Adjustment.Reason;
        public string State => Adjustment.VoidedAtUtc.HasValue ? "Đã hủy" : "Đang áp dụng";
        public string? VoidReason => Adjustment.VoidReason;
    }
    private sealed record Entry(Guid EmployeeId, string Kind, decimal Amount, string Reason, Guid? AdjustmentId, string? RowVersion);
    private sealed record EmployeeChoice(Guid Id, string Label);

    private readonly ApiPayrollWorkspace _api;
    private readonly ApiPayrollWorkspace.Period? _fixedPeriod;
    private ApiPayrollWorkspace.Access? _access;
    private Guid? _periodId;
    private readonly ComboBox _periods = new() { AccessibleName = "Kỳ lương thưởng phạt", Width = 180,
        DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = nameof(ApiPayrollWorkspace.Period.PeriodCode),
        Margin = new Padding(5, 4, 16, 0) };
    private readonly Button _add = HrmTheme.RegisterAction("Thêm khoản", 100, primary: true);
    private readonly Button _void = HrmTheme.RegisterAction("Hủy khoản đã chọn", 145);
    private readonly Button _reload = HrmTheme.RegisterAction("Tải lại", 72);
    private readonly DataGridView _grid = UIHelper.CreateStyledDataGridView("dgvDieuChinhLuongChung");
    private readonly Label _status = new() { Dock = DockStyle.Top, Height = 56, TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = HrmTheme.Navy, AccessibleName = "Trạng thái điều chỉnh lương" };
    private bool _editable;
    private bool _busy;
    private Entry? _pending;
    private string? _pendingKey;

    internal bool Changed { get; private set; }
    internal bool Busy => _busy;

    internal ucDieuChinhLuong(ApiPayrollWorkspace api, ApiPayrollWorkspace.Period? period = null)
    {
        _api = api;
        _fixedPeriod = period;
        Dock = DockStyle.Fill;
        Padding = new Padding(16);
        BackColor = HrmTheme.Canvas;
        _grid.Dock = DockStyle.Fill;
        _grid.AutoGenerateColumns = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
        _grid.MultiSelect = false;
        _grid.ReadOnly = true;
        Column("Employee", "Nhân viên", 120);
        Column("Kind", "Loại khoản", 95, wrap: true);
        Column("Amount", "Số tiền (đ)", 80, "#,0.##");
        Column("Reason", "Lý do", 140, wrap: true);
        Column("State", "Trạng thái", 100, wrap: true);
        Column("VoidReason", "Lý do hủy", 110, wrap: true);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(10, 6, 0, 0),
            BackColor = HrmTheme.Surface };
        if (period is null)
        {
            var periodLabel = FieldLabel("Kỳ lương");
            periodLabel.Margin = new Padding(3, 7, 3, 0);
            actions.Controls.AddRange([periodLabel, _periods]);
        }
        actions.Controls.AddRange([_add, _void, _reload]);
        Controls.AddRange([_grid, _status, actions]);
        if (period is null)
        {
            var title = UIHelper.CreateModuleTitleLabel("Thưởng phạt", Point.Empty);
            title.Dock = DockStyle.Top;
            title.Height = 38;
            Controls.Add(title);
        }
        _add.Click += async (_, _) => await RunAsync(AddAsync);
        _void.Click += async (_, _) => await RunAsync(VoidAsync);
        _reload.Click += async (_, _) => await RunAsync(LoadPeriodsAsync);
        _periods.SelectionChangeCommitted += async (_, _) => await RunAsync(() => SelectPeriodAsync(_periods.SelectedItem as ApiPayrollWorkspace.Period));
        _grid.SelectionChanged += (_, _) => UpdateActions();
        Load += async (_, _) => await RunAsync(LoadPeriodsAsync);
        UpdateActions();
    }

    private Row? Selected => _grid.CurrentRow?.DataBoundItem as Row;

    private void Column(string property, string label, float weight, string? format = null, bool wrap = false)
    {
        var column = new DataGridViewTextBoxColumn { DataPropertyName = property, HeaderText = label,
            FillWeight = weight, MinimumWidth = 65 };
        column.DefaultCellStyle.Format = format ?? "";
        column.DefaultCellStyle.FormatProvider = CultureInfo.GetCultureInfo("vi-VN");
        column.DefaultCellStyle.WrapMode = wrap ? DataGridViewTriState.True : DataGridViewTriState.False;
        _grid.Columns.Add(column);
    }

    private void UpdateActions()
    {
        _add.Enabled = _editable && !_busy;
        _void.Enabled = _editable && !_busy && Selected is { Adjustment.VoidedAtUtc: null };
        _reload.Enabled = !_busy;
        _periods.Enabled = !_busy && _access?.Can("read_all") == true && _periods.Items.Count > 0;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        UpdateActions();
        try { await action(); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException)
        {
            if (!IsDisposed)
                _status.Text = ex is HttpRequestException { StatusCode: not null } http
                    ? http.Message : "Không tải hoặc lưu được điều chỉnh. Kiểm tra kết nối và thử lại.";
        }
        finally
        {
            _busy = false;
            if (!IsDisposed) UpdateActions();
        }
    }

    private async Task LoadPeriodsAsync()
    {
        _editable = false;
        _status.Text = "Đang tải kỳ lương…";
        _access = await _api.AccessAsync();
        if (IsDisposed) return;
        if (!_access.Can("read_all"))
        {
            _grid.DataSource = null;
            _status.Text = "Bạn chưa có quyền xem các khoản điều chỉnh.";
            return;
        }
        if (_fixedPeriod is not null)
        {
            await SelectPeriodAsync(_fixedPeriod);
            return;
        }
        var periods = (await _api.PeriodsAsync()).OrderByDescending(period => period.PeriodCode).ToList();
        if (IsDisposed) return;
        _periods.DataSource = periods;
        var selected = periods.FindIndex(period => period.Id == _periodId);
        _periods.SelectedIndex = selected >= 0 ? selected : periods.Count > 0 ? 0 : -1;
        await SelectPeriodAsync(_periods.SelectedItem as ApiPayrollWorkspace.Period);
    }

    private async Task SelectPeriodAsync(ApiPayrollWorkspace.Period? period)
    {
        if (_periodId != period?.Id)
        {
            _grid.DataSource = null;
            _pending = null;
            _pendingKey = null;
            _periodId = period?.Id;
        }
        if (_periodId is null)
        {
            _editable = false;
            _status.Text = "Chưa có kỳ lương. Chọn Bảng lương để tạo kỳ.";
            return;
        }
        await RefreshAsync();
    }

    private async Task RefreshAsync(string? message = null)
    {
        if (_periodId is not { } id) return;
        _editable = false;
        _status.Text = "Đang tải các khoản điều chỉnh…";
        var period = await _api.PeriodAsync(id);
        var adjustments = await _api.AdjustmentsAsync(id);
        Dictionary<Guid, ApiPayrollWorkspace.Employee> names;
        try { names = await _api.EmployeesAsync(adjustments.Select(row => row.EmployeeId)); }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Forbidden) { names = []; }
        if (IsDisposed) return;
        _grid.DataSource = adjustments.Select(row => new Row(row, names.GetValueOrDefault(row.EmployeeId)?.FullName
            ?? row.EmployeeId.ToString())).ToList();
        var closed = period.Status is "Published" or "Locked";
        _editable = _access?.Can("calculate") == true && !closed;
        _status.Text = message ?? (closed ? "Kỳ đã công bố hoặc khóa. Chỉ có thể tra cứu." :
            adjustments.Length == 0 ? "Kỳ này chưa có khoản điều chỉnh." : $"{adjustments.Length} khoản điều chỉnh đã ghi nhận.");
    }

    private async Task AddAsync()
    {
        if (_periodId is not { } id) return;
        var people = (await _api.ListEmployeesAsync()).OrderBy(person => person.FullName)
            .Select(person => new EmployeeChoice(person.Id, $"{person.FullName} · {person.EmployeeCode}")).ToArray();
        if (IsDisposed) return;
        if (people.Length == 0)
        {
            _status.Text = "Không có nhân viên trong phạm vi tài khoản.";
            return;
        }
        var entry = Prompt(people, null);
        if (entry is null) return;
        await _api.AddAdjustmentAsync(id, entry.EmployeeId, entry.Kind, entry.Amount, entry.Reason, KeyFor(entry));
        await SavedAsync("Đã thêm khoản điều chỉnh. Tính lại kỳ lương để cập nhật số tiền.");
    }

    private async Task VoidAsync()
    {
        if (Selected?.Adjustment is not { VoidedAtUtc: null } adjustment) return;
        var entry = Prompt(null, adjustment);
        if (entry is null) return;
        await _api.VoidAdjustmentAsync(adjustment, entry.Reason, KeyFor(entry));
        await SavedAsync("Đã hủy khoản điều chỉnh. Tính lại kỳ lương để cập nhật số tiền.");
    }

    private string KeyFor(Entry entry)
    {
        if (_pending != entry) _pendingKey = Guid.NewGuid().ToString();
        _pending = entry;
        return _pendingKey!;
    }

    private async Task SavedAsync(string message)
    {
        Changed = true;
        _pending = null;
        _pendingKey = null;
        if (!IsDisposed) await RefreshAsync(message);
    }

    private Entry? Prompt(EmployeeChoice[]? people, ApiPayrollWorkspace.Adjustment? adjustment)
    {
        using var dialog = new Form { Text = adjustment is null ? "Thêm khoản điều chỉnh" : "Hủy khoản điều chỉnh",
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false, Font = Font,
            ClientSize = new Size(460, people is null ? 193 : 345), Padding = new Padding(16), BackColor = HrmTheme.Surface };
        var fields = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var employee = new ComboBox { Width = 408, DropDownStyle = ComboBoxStyle.DropDownList,
            DisplayMember = nameof(EmployeeChoice.Label), AccessibleName = "Nhân viên" };
        var kind = new ComboBox { Width = 408, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Loại khoản" };
        var amount = new NumericUpDown { Width = 180, Minimum = 0.01m, Maximum = 1_000_000_000_000m,
            DecimalPlaces = 2, ThousandsSeparator = true, Value = 0.01m, AccessibleName = "Số tiền" };
        var reason = new TextBox { Width = 408, Height = 60, Multiline = true, MaxLength = 500, AccessibleName = "Lý do" };
        if (people is not null)
        {
            employee.DataSource = people;
            employee.SelectedIndex = -1;
            kind.Items.AddRange(Kinds.Select(item => (object)item.Label).ToArray());
            kind.SelectedIndex = 0;
            fields.Controls.AddRange([FieldLabel("Nhân viên"), employee, FieldLabel("Loại khoản"), kind, FieldLabel("Số tiền (đ)"), amount]);
        }
        else
        {
            fields.Controls.Add(FieldLabel($"{KindLabel(adjustment!.Kind)} · {adjustment.Amount:#,0.##} đ"));
        }
        if (_pending is { } pending && pending.AdjustmentId == adjustment?.Id)
        {
            reason.Text = pending.Reason;
            if (people is not null)
            {
                employee.SelectedIndex = Array.FindIndex(people, person => person.Id == pending.EmployeeId);
                kind.SelectedIndex = Array.FindIndex(Kinds, item => item.Code == pending.Kind);
                amount.Value = pending.Amount;
            }
        }
        fields.Controls.AddRange([FieldLabel("Lý do (10–500 ký tự)"), reason]);
        var ok = HrmTheme.RegisterAction("Xác nhận", 92, primary: true);
        var cancel = HrmTheme.RegisterAction("Quay lại", 82);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        void Validate() => ok.Enabled = reason.Text.Trim().Length >= 10 &&
            (people is null || (employee.SelectedItem is EmployeeChoice && kind.SelectedIndex >= 0));
        reason.TextChanged += (_, _) => Validate();
        employee.SelectedIndexChanged += (_, _) => Validate();
        kind.SelectedIndexChanged += (_, _) => Validate();
        Validate();
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 39, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.AddRange([cancel, ok]);
        dialog.Controls.AddRange([fields, buttons]);
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;
        if (dialog.ShowDialog(this) != DialogResult.OK) return null;
        return adjustment is null
            ? new Entry(((EmployeeChoice)employee.SelectedItem!).Id, Kinds[kind.SelectedIndex].Code,
                amount.Value, reason.Text.Trim(), null, null)
            : new Entry(adjustment.EmployeeId, adjustment.Kind, adjustment.Amount, reason.Text.Trim(),
                adjustment.Id, adjustment.RowVersion);
    }

    private static Label FieldLabel(string text) => new() { Text = text, AutoSize = true, ForeColor = HrmTheme.Navy };

    private static string KindLabel(string kind) => Kinds.FirstOrDefault(item => item.Code == kind).Label ?? kind;
}
