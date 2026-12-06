using HRM.GUI.Helpers;
using HRM.GUI.Integration;

namespace HRM.GUI.Forms.Main.TaiKhoan;

internal sealed class frmPhamViNhanSu : Form
{
    private readonly ApiAccountWorkspace _api;
    private readonly Guid _accountId;
    private readonly TextBox _search = new() { Width = 190, MaxLength = 100, Margin = new Padding(0, 5, 8, 0),
        PlaceholderText = "Tên hoặc mã nhân viên", AccessibleName = "Tìm nhân viên phân quyền" };
    private readonly ComboBox _filter = new() { Width = 116, DropDownStyle = ComboBoxStyle.DropDownList,
        Margin = new Padding(0, 5, 8, 0), AccessibleName = "Lọc trạng thái phạm vi" };
    private readonly DataGridView _grid = UIHelper.CreateStyledDataGridView("dgvPhamViNhanSuChung");
    private readonly Button _find = HrmTheme.RegisterAction("Tìm", 66, primary: true);
    private readonly Button _previous = HrmTheme.RegisterAction("Trang trước", 91);
    private readonly Button _next = HrmTheme.RegisterAction("Trang sau", 90);
    private readonly Button _grant = HrmTheme.RegisterAction("Cấp phạm vi", 110, primary: true);
    private readonly Button _revoke = HrmTheme.RegisterAction("Thu hồi", 90);
    private readonly TextBox _reason = new() { MaxLength = 500, AccessibleName = "Lý do thay đổi phạm vi",
        PlaceholderText = "Lý do cấp hoặc thu hồi phạm vi", Dock = DockStyle.Top };
    private readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 40, TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = HrmTheme.Navy, AccessibleName = "Trạng thái phạm vi hồ sơ" };
    private int _page = 1;
    private long _count;
    private bool _busy;
    private string _keyword = "";
    private bool? _assigned;

    internal frmPhamViNhanSu(ApiAccountWorkspace api, ApiAccountWorkspace.Account account)
    {
        _api = api;
        _accountId = account.Id;
        Text = $"Phạm vi hồ sơ · {account.Username}";
        ClientSize = new Size(750, 494);
        MinimumSize = new Size(660, 370);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        Padding = new Padding(16);
        BackColor = HrmTheme.Canvas;
        _filter.Items.AddRange(["Tất cả", "Đã cấp", "Chưa cấp"]);
        _filter.SelectedIndex = 0;
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 43, WrapContents = false };
        top.Controls.AddRange([_search, _filter, _find, _previous, _next]);
        _grid.Dock = DockStyle.Fill;
        _grid.AutoGenerateColumns = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        AddColumn("EmployeeCode", "Mã nhân viên", 95);
        AddColumn("FullName", "Họ và tên", 175);
        AddColumn("StateLabel", "Phạm vi", 92);
        var close = HrmTheme.RegisterAction("Đóng", 75);
        close.DialogResult = DialogResult.Cancel;
        CancelButton = close;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 43 };
        buttons.Controls.AddRange([_grant, _revoke, close]);
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 76, Padding = new Padding(0, 5, 0, 0) };
        bottom.Controls.AddRange([_reason, buttons]);
        Controls.AddRange([_grid, _status, bottom, top]);
        _grid.SelectionChanged += (_, _) => UpdateActions();
        _reason.TextChanged += (_, _) => UpdateActions();
        _find.Click += async (_, _) => await SearchAsync();
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await SearchAsync();
        };
        _filter.SelectedIndexChanged += async (_, _) => await SearchAsync();
        _previous.Click += async (_, _) => await RunAsync(() => ReadAsync(_page - 1));
        _next.Click += async (_, _) => await RunAsync(() => ReadAsync(_page + 1));
        _grant.Click += async (_, _) => await RunAsync(GrantAsync);
        _revoke.Click += async (_, _) => await RunAsync(RevokeAsync);
        Shown += async (_, _) => await RunAsync(() => ReadAsync(1));
        FormClosing += (_, e) => e.Cancel = _busy;
        UpdateActions();
    }

    private void AddColumn(string property, string title, float weight) =>
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = property, HeaderText = title, FillWeight = weight });

    private ApiAccountWorkspace.ScopeEmployee[] Selected =>
        _grid.SelectedRows.Cast<DataGridViewRow>().Select(row => row.DataBoundItem).OfType<ApiAccountWorkspace.ScopeEmployee>().ToArray();

    private void UpdateActions()
    {
        var selected = Selected;
        var validReason = !string.IsNullOrWhiteSpace(_reason.Text);
        _grant.Enabled = !_busy && validReason && selected.Any(employee => !employee.IsAssigned);
        _revoke.Enabled = !_busy && validReason && selected is [{ IsAssigned: true }];
        _search.Enabled = _filter.Enabled = _find.Enabled = _reason.Enabled = !_busy;
        _previous.Enabled = !_busy && _page > 1;
        _next.Enabled = !_busy && _page * 20L < _count;
    }

    private Task SearchAsync() => RunAsync(async () =>
    {
        _keyword = _search.Text.Trim();
        _assigned = _filter.SelectedIndex switch { 1 => true, 2 => false, _ => null };
        await ReadAsync(1);
    });

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        UpdateActions();
        try { await action(); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException)
        {
            _status.Text = ex is HttpRequestException { StatusCode: not null } http ? http.Message :
                "Không tải hoặc lưu được phạm vi. Kiểm tra kết nối và thử lại.";
        }
        finally { _busy = false; UpdateActions(); }
    }

    private async Task ReadAsync(int page, string? notice = null)
    {
        _status.Text = "Đang tải hồ sơ…";
        _grid.DataSource = null;
        _count = 0;
        var result = await _api.ListScopeAsync(_accountId, page, _keyword, _assigned);
        _count = result.TotalCount;
        _page = page;
        _grid.DataSource = result.Items;
        _status.Text = notice ?? (_count == 0 ? "Không tìm thấy hồ sơ." : $"Trang {_page} · {_count} hồ sơ");
    }

    private async Task GrantAsync()
    {
        var ids = Selected.Where(employee => !employee.IsAssigned).Select(employee => employee.EmployeeId).ToArray();
        if (ids.Length == 0) return;
        await _api.AssignScopeAsync(_accountId, ids, _reason.Text.Trim());
        _reason.Clear();
        await ReadAsync(1, $"Đã cấp phạm vi cho {ids.Length} hồ sơ.");
    }

    private async Task RevokeAsync()
    {
        if (Selected is not [{ IsAssigned: true } employee]) return;
        await _api.RevokeScopeAsync(_accountId, employee.EmployeeId, _reason.Text.Trim());
        _reason.Clear();
        await ReadAsync(1, "Đã thu hồi phạm vi của hồ sơ đã chọn.");
    }
}
