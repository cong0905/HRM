using System.Globalization;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;

namespace HRM.GUI.Forms.Main.BangLuong;

internal sealed class frmLichSuMucLuong : Form
{
    private sealed record EmployeeChoice(Guid Id, string Label);
    private sealed record Entry(Guid EmployeeId, DateOnly EffectiveFrom, decimal MonthlyBase, string Reason);
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private readonly ApiPayrollWorkspace _api;
    private readonly ComboBox _employee = new()
    {
        Width = 390, DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = nameof(EmployeeChoice.Label),
        AccessibleName = "Nhân viên xem lịch sử lương", AutoCompleteSource = AutoCompleteSource.ListItems,
        AutoCompleteMode = AutoCompleteMode.SuggestAppend, Margin = new Padding(0, 5, 8, 0)
    };
    private readonly Button _add = HrmTheme.RegisterAction("Thêm mức lương", 130, primary: true);
    private readonly Button _reload = HrmTheme.RegisterAction("Tải lại", 78);
    private readonly DataGridView _grid = UIHelper.CreateStyledDataGridView("dgvLichSuMucLuongChung");
    private readonly Label _status = new()
    {
        Dock = DockStyle.Bottom, Height = 50, TextAlign = ContentAlignment.MiddleLeft, ForeColor = HrmTheme.Navy,
        AccessibleName = "Trạng thái lịch sử mức lương"
    };
    private bool _busy;
    private bool _bindEmployees;
    private bool _loaded;
    private Entry? _pending;
    private string? _pendingKey;
    internal bool Changed { get; private set; }

    internal frmLichSuMucLuong(ApiPayrollWorkspace api)
    {
        _api = api;
        Text = "Lịch sử mức lương";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        ClientSize = new Size(750, 445);
        MinimumSize = new Size(590, 360);
        Padding = new Padding(16);
        BackColor = HrmTheme.Canvas;
        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, WrapContents = false };
        filters.Controls.AddRange([_employee, _reload]);
        var close = HrmTheme.RegisterAction("Đóng", 74);
        close.DialogResult = DialogResult.Cancel;
        CancelButton = close;
        var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 39, FlowDirection = FlowDirection.RightToLeft };
        actions.Controls.AddRange([close, _add]);
        _grid.Dock = DockStyle.Fill;
        _grid.AutoGenerateColumns = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        var start = Column("EffectiveFrom", "Có hiệu lực từ", 92);
        start.DefaultCellStyle.Format = "dd/MM/yyyy";
        var end = Column("EffectiveTo", "Có hiệu lực đến", 92);
        end.DefaultCellStyle.Format = "dd/MM/yyyy";
        end.DefaultCellStyle.NullValue = "Đang tiếp tục";
        var amount = Column("MonthlyBase", "Mức lương (đ)", 108);
        amount.DefaultCellStyle.Format = "#,0.##";
        amount.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        Column("Reason", "Lý do", 155);
        Controls.AddRange([_grid, _status, actions, filters]);
        Shown += async (_, _) => await RunAsync(LoadEmployeesAsync);
        _employee.SelectedIndexChanged += async (_, _) =>
        {
            if (!_bindEmployees) await RunAsync(() => RefreshAsync());
        };
        _reload.Click += async (_, _) => await RunAsync(_employee.DataSource is null ? LoadEmployeesAsync : () => RefreshAsync());
        _add.Click += async (_, _) => await RunAsync(AppendAsync);
        FormClosing += (_, e) => e.Cancel = _busy;
        UpdateActions();
    }

    private DataGridViewTextBoxColumn Column(string property, string title, float weight)
    {
        var column = new DataGridViewTextBoxColumn { DataPropertyName = property, HeaderText = title, FillWeight = weight };
        column.DefaultCellStyle.FormatProvider = Vietnamese;
        _grid.Columns.Add(column);
        return column;
    }

    private void UpdateActions()
    {
        _employee.Enabled = !_busy && _employee.Items.Count > 0;
        _reload.Enabled = !_busy;
        _add.Enabled = !_busy && _loaded && _employee.SelectedItem is EmployeeChoice;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        UpdateActions();
        try { await action(); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException)
        {
            _status.Text = ex is HttpRequestException { StatusCode: not null } http
                ? http.Message : "Không tải hoặc lưu được lịch sử mức lương. Hãy thử lại.";
        }
        finally
        {
            _busy = false;
            UpdateActions();
        }
    }

    private async Task LoadEmployeesAsync()
    {
        _status.Text = "Đang tải danh sách nhân viên…";
        var people = (await _api.ListEmployeesAsync()).OrderBy(person => person.FullName)
            .Select(person => new EmployeeChoice(person.Id, $"{person.FullName} · {person.EmployeeCode}")).ToArray();
        _bindEmployees = true;
        _employee.DataSource = people;
        _employee.SelectedIndex = -1;
        _bindEmployees = false;
        _status.Text = people.Length == 0 ? "Danh sách nhân viên trống." : "Chọn nhân viên để xem các mức lương theo ngày hiệu lực.";
    }

    private async Task RefreshAsync(string? message = null)
    {
        _grid.DataSource = null;
        _loaded = false;
        if (_employee.SelectedItem is not EmployeeChoice employee)
        {
            _status.Text = "Chọn một nhân viên.";
            return;
        }
        _status.Text = "Đang tải lịch sử mức lương…";
        var rates = await _api.SalaryHistoryAsync(employee.Id);
        _grid.DataSource = rates.OrderByDescending(rate => rate.EffectiveFrom).ToArray();
        _loaded = true;
        _status.Text = message ?? (rates.Length == 0 ? "Nhân viên chưa có mức lương trong dữ liệu chung." :
            $"{rates.Length} mức lương đã ghi nhận.");
    }

    private async Task AppendAsync()
    {
        if (_employee.SelectedItem is not EmployeeChoice employee) return;
        var existing = (ApiPayrollWorkspace.SalaryRate[]?)_grid.DataSource;
        var last = existing?.FirstOrDefault();
        var entry = Prompt(employee, last);
        if (entry is null) return;
        if (entry != _pending) _pendingKey = Guid.NewGuid().ToString();
        _pending = entry;
        await _api.AppendSalaryAsync(entry.EmployeeId, entry.EffectiveFrom, entry.MonthlyBase, entry.Reason, _pendingKey!);
        Changed = true;
        _pending = null;
        _pendingKey = null;
        await RefreshAsync($"Đã lưu mức lương có hiệu lực từ {entry.EffectiveFrom:dd/MM/yyyy}.");
    }

    private Entry? Prompt(EmployeeChoice employee, ApiPayrollWorkspace.SalaryRate? last)
    {
        var maxDate = new DateTime(2100, 12, 31);
        var today = DateTime.Today;
        var suggested = last is not null && last.EffectiveFrom >= DateOnly.FromDateTime(today)
            ? last.EffectiveFrom.ToDateTime(TimeOnly.MinValue).AddDays(1) : today;
        if (suggested > maxDate)
        {
            _status.Text = "Mức lương gần nhất đã có ngày hiệu lực cuối cùng được hỗ trợ.";
            return null;
        }

        var previousAttempt = _pending?.EmployeeId == employee.Id ? _pending : null;
        using var dialog = new Form { Text = "Thêm mức lương theo ngày hiệu lực", StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false,
            ClientSize = new Size(480, 318), Padding = new Padding(16), Font = Font, BackColor = HrmTheme.Surface };
        var fields = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var date = new DateTimePicker
        {
            Width = 180, Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy",
            MinDate = new DateTime(2000, 1, 1), MaxDate = maxDate,
            Value = previousAttempt?.EffectiveFrom.ToDateTime(TimeOnly.MinValue) ?? suggested, AccessibleName = "Ngày hiệu lực"
        };
        var amount = new NumericUpDown
        {
            Width = 222, Minimum = 0, Maximum = 1_000_000_000_000m, DecimalPlaces = 2, ThousandsSeparator = true,
            Value = previousAttempt?.MonthlyBase ?? last?.MonthlyBase ?? 0m, AccessibleName = "Mức lương mới"
        };
        var reason = new TextBox { Width = 419, Height = 63, Multiline = true, MaxLength = 500,
            Text = previousAttempt?.Reason ?? "", AccessibleName = "Lý do thay đổi lương" };
        fields.Controls.AddRange([FieldLabel(employee.Label), FieldLabel("Ngày hiệu lực"), date, FieldLabel("Mức lương mới (đ)"),
            amount, FieldLabel("Lý do (10–500 ký tự)"), reason]);
        var ok = HrmTheme.RegisterAction("Lưu mức lương", 125, primary: true);
        var cancel = HrmTheme.RegisterAction("Quay lại", 80);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        void Validate() => ok.Enabled = reason.Text.Trim().Length >= 10 &&
            (last is null || DateOnly.FromDateTime(date.Value) > last.EffectiveFrom);
        date.ValueChanged += (_, _) => Validate();
        reason.TextChanged += (_, _) => Validate();
        Validate();
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 39, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.AddRange([cancel, ok]);
        dialog.Controls.AddRange([fields, buttons]);
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;
        return dialog.ShowDialog(this) == DialogResult.OK
            ? new(employee.Id, DateOnly.FromDateTime(date.Value), amount.Value, reason.Text.Trim()) : null;
    }

    private static Label FieldLabel(string text) => new() { Text = text, AutoSize = true, ForeColor = HrmTheme.Navy };
}
