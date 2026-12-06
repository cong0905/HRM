using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;

namespace HRM.GUI.Forms.Main.NghiPhep;

internal sealed class frmCapQuyPhep : Form
{
    private readonly IDonNghiPhepService _service;
    private readonly ComboBox _employee = new() { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Nhân viên" };
    private readonly NumericUpDown _year = new() { Minimum = 2000, Maximum = 2100, AccessibleName = "Năm cấp phép",
        Value = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year };
    private readonly NumericUpDown _days = new() { Minimum = 1, Maximum = 365, DecimalPlaces = 2,
        Increment = 0.5m, Value = 12, AccessibleName = "Số ngày cấp" };
    private readonly TextBox _reason = new() { Multiline = true, Height = 68, MaxLength = 500, AccessibleName = "Lý do cấp quỹ" };
    private readonly Label _balance = new() { AutoSize = true, ForeColor = HrmTheme.Navy, Text = "Chọn nhân viên để xem quỹ phép." };
    private readonly Label _notice = new() { AutoSize = true, ForeColor = HrmTheme.Muted };
    private readonly Button _grant = new() { Text = "Cấp quỹ phép", Width = 132, Height = 34, Enabled = false };
    private bool _isGranting;
    private bool _canGrant;
    private int _revision;
    private (Guid Employee, int Year, decimal Days, string Reason)? _request;
    private string? _key;

    public frmCapQuyPhep(IDonNghiPhepService service)
    {
        _service = service;
        Text = "Cấp quỹ phép năm";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 430);
        MinimumSize = new Size(465, 465);
        BackColor = HrmTheme.Surface;
        Font = new Font("Segoe UI", 10);
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(20, 16, 20, 12), ColumnCount = 1
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(content);
        void AddField(string label, Control field)
        {
            content.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = HrmTheme.Navy });
            field.Dock = DockStyle.Fill;
            field.Margin = new Padding(0, 2, 0, 10);
            content.Controls.Add(field);
        }
        AddField("Nhân viên", _employee);
        AddField("Năm cấp phép", _year);
        _balance.Margin = new Padding(0, 4, 0, 12);
        _balance.MaximumSize = new Size(410, 0);
        content.Controls.Add(_balance);
        AddField("Số ngày cấp", _days);
        AddField("Lý do cấp quỹ", _reason);
        _notice.MaximumSize = new Size(410, 0);
        content.Controls.Add(_notice);
        var close = new Button { Text = "Đóng", Width = 76, Height = 34 };
        HrmTheme.StyleButton(close);
        HrmTheme.StyleButton(_grant, primary: true);
        var actions = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        actions.Controls.AddRange([_grant, close]);
        content.Controls.Add(actions);
        close.Click += (_, _) => Close();
        _grant.Click += async (_, _) => await GrantAsync();
        _employee.SelectedIndexChanged += async (_, _) => await ChangeTargetAsync();
        _year.ValueChanged += async (_, _) => await ChangeTargetAsync();
        _reason.TextChanged += (_, _) => UpdateControls();
        Shown += async (_, _) => await LoadEmployeesAsync();
        FormClosing += (_, args) => args.Cancel = _isGranting;
        UpdateControls();
    }

    private void UpdateControls()
    {
        _employee.Enabled = !_isGranting;
        _year.Enabled = !_isGranting;
        _days.Enabled = _reason.Enabled = !_isGranting && _canGrant;
        _grant.Enabled = _reason.Enabled && !string.IsNullOrWhiteSpace(_reason.Text);
    }

    private async Task LoadEmployeesAsync()
    {
        try
        {
            var employees = await _service.GetNhanVienCapPhepAsync();
            if (IsDisposed) return;
            _employee.DisplayMember = nameof(NhanVienCapPhepDTO.HoTenVaMa);
            _employee.DataSource = employees;
            _employee.SelectedIndex = -1;
        }
        catch (Exception ex) { if (!IsDisposed) _notice.Text = ex.Message; }
    }

    private async Task RefreshBalanceAsync()
    {
        var revision = ++_revision;
        _canGrant = false;
        _notice.Text = "";
        UpdateControls();
        if (_employee.SelectedItem is not NhanVienCapPhepDTO employee)
        {
            _balance.Text = "Chọn nhân viên để xem quỹ phép.";
            return;
        }
        _balance.Text = "Đang tải quỹ phép…";
        try
        {
            var balance = await _service.GetQuyPhepNhanVienAsync(employee.Id, (int)_year.Value);
            if (IsDisposed || revision != _revision) return;
            _balance.Text = balance is null ? "Chưa cấp quỹ phép cho năm này."
                : $"Được cấp {balance.TongSoNgayPhep:0.##} ngày · Đã dùng {balance.SoNgayDaSuDung:0.##} ngày · Còn {balance.SoNgayConLai:0.##} ngày";
            _canGrant = balance is null;
            UpdateControls();
        }
        catch (Exception ex)
        {
            if (IsDisposed || revision != _revision) return;
            _balance.Text = "Không thể tải quỹ phép.";
            _notice.Text = ex.Message;
        }
    }

    private Task ChangeTargetAsync()
    {
        _reason.Clear();
        _days.Value = 12;
        return RefreshBalanceAsync();
    }

    private async Task GrantAsync()
    {
        if (!_grant.Enabled || _employee.SelectedItem is not NhanVienCapPhepDTO employee) return;
        var draft = (Employee: employee.Id, Year: (int)_year.Value, Days: _days.Value, Reason: _reason.Text.Trim());
        if (_request != draft)
        {
            _key = Guid.NewGuid().ToString();
            _request = draft;
        }
        _isGranting = true;
        UpdateControls();
        var notice = "";
        try
        {
            await _service.CapQuyPhepAsync(draft.Employee, draft.Year, draft.Days, draft.Reason, _key!);
            _request = null;
            _reason.Clear();
            notice = "Đã cấp quỹ phép và ghi lịch sử thay đổi.";
        }
        catch (Exception ex) { notice = ex.Message; }
        finally
        {
            await RefreshBalanceAsync();
            _isGranting = false;
            _notice.Text = notice;
            UpdateControls();
        }
    }
}
