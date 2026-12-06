using HRM.GUI.Helpers;
using HRM.GUI.Integration;

namespace HRM.GUI.Forms.Main.TaiKhoan;

internal sealed class ucTaiKhoanChung : UserControl
{
    private enum AccountAction { AssignRoles, Disable, Enable }
    private static readonly string[] RoleCodes = ["Employee", "HR", "Payroll", "SystemAdmin"];
    private readonly ApiAccountWorkspace _api;
    private readonly TextBox _search = new() { Width = 208, PlaceholderText = "Tên đăng nhập", MaxLength = 256,
        Margin = new Padding(0, 5, 8, 0), AccessibleName = "Tìm tài khoản" };
    private readonly Button _find = HrmTheme.RegisterAction("Tìm", 68, primary: true);
    private readonly Button _reset = HrmTheme.RegisterAction("Xóa bộ lọc", 98);
    private readonly Button _roles = HrmTheme.RegisterAction("Đổi vai trò", 104);
    private readonly Button _disable = HrmTheme.RegisterAction("Khóa tài khoản", 122);
    private readonly Button _scope = HrmTheme.RegisterAction("Phạm vi hồ sơ", 125);
    private readonly Button _create = HrmTheme.RegisterAction("Thêm nhân viên", 123);
    private readonly Button _previous = HrmTheme.RegisterAction("Trang trước", 94);
    private readonly Button _next = HrmTheme.RegisterAction("Trang sau", 90);
    private readonly DataGridView _grid = UIHelper.CreateStyledDataGridView("dgvTaiKhoanChung");
    private readonly Label _status = new() { Dock = DockStyle.Top, Height = 42, TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = HrmTheme.Navy, AutoEllipsis = true, AccessibleName = "Trạng thái tài khoản chung" };
    private HrmApiSession.AccountAccess? _access;
    private bool _busy;
    private int _page = 1;
    private long _count;
    private string _username = "";

    internal ucTaiKhoanChung(HrmApiSession session, Action openEmployees)
    {
        _api = new(session);
        Dock = DockStyle.Fill;
        BackColor = HrmTheme.Canvas;
        var title = UIHelper.CreateModuleTitleLabel("Tài khoản dùng chung", new Point(20, 14));
        var toolbar = HrmTheme.CreateRegisterToolbar(this, [_search, _find, _reset, _previous, _next],
            [_roles, _scope, _disable, _create]);
        var list = new Panel { BackColor = HrmTheme.Surface,
            Bounds = new Rectangle(20, toolbar.Bottom + 12, Math.Max(0, Width - 40), Math.Max(0, Height - toolbar.Bottom - 30)),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        _grid.Dock = DockStyle.Fill;
        _grid.MultiSelect = false;
        _grid.AutoGenerateColumns = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        AddColumn("Username", "Tên đăng nhập", 105);
        AddColumn("RoleLabels", "Vai trò", 140);
        AddColumn("StateLabel", "Trạng thái", 100);
        list.Controls.AddRange([_grid, _status]);
        Controls.AddRange([title, toolbar, list]);
        _grid.SelectionChanged += (_, _) => UpdateActions();
        _find.Click += async (_, _) => await FilterAsync();
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await FilterAsync();
        };
        _reset.Click += async (_, _) => { _search.Clear(); await FilterAsync(); };
        _previous.Click += async (_, _) => await RunAsync(() => RefreshAsync(_page - 1));
        _next.Click += async (_, _) => await RunAsync(() => RefreshAsync(_page + 1));
        _roles.Click += async (_, _) => await EditAsync(AccountAction.AssignRoles);
        _disable.Click += async (_, _) => await EditAsync(Selected?.CanEnable == true ? AccountAction.Enable : AccountAction.Disable);
        _scope.Click += (_, _) =>
        {
            if (Selected is not { } account) return;
            using var dialog = new frmPhamViNhanSu(_api, account);
            dialog.ShowDialog(this);
        };
        _create.Click += (_, _) => openEmployees();
        Load += async (_, _) => await RunAsync(() => RefreshAsync(1));
        UpdateActions();
    }

    private void AddColumn(string property, string title, float weight) =>
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = property, HeaderText = title, FillWeight = weight });

    private ApiAccountWorkspace.Account? Selected => _grid.CurrentRow?.DataBoundItem as ApiAccountWorkspace.Account;

    private void UpdateActions()
    {
        var access = _access;
        var selected = Selected;
        var target = selected is not null && access is not null && selected.Id != access.Id;
        _roles.Visible = access?.Can("accounts.assign_roles") == true;
        _disable.Visible = access?.Can("accounts.manage") == true;
        _scope.Visible = access?.Can("hr.scope_manage") == true;
        _create.Visible = access?.Can("employees.manage") == true;
        _roles.Enabled = !_busy && target;
        _disable.Text = selected?.CanEnable == true ? "Mở khóa" : "Khóa tài khoản";
        _disable.Enabled = !_busy && target && (selected!.IsActive || selected.CanEnable);
        _scope.Enabled = !_busy && target && selected!.Roles.Contains("HR", StringComparer.Ordinal);
        _search.Enabled = _find.Enabled = _reset.Enabled = _create.Enabled = !_busy;
        _previous.Enabled = !_busy && _page > 1;
        _next.Enabled = !_busy && _page * 20L < _count;
    }

    private Task FilterAsync() => RunAsync(async () =>
    {
        _username = _search.Text.Trim();
        await RefreshAsync(1);
    });

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        UpdateActions();
        try { await action(); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException)
        {
            if (!IsDisposed)
                _status.Text = ex is HttpRequestException { StatusCode: not null } http ? http.Message :
                    "Không tải hoặc lưu được tài khoản. Kiểm tra kết nối và thử lại.";
        }
        finally
        {
            _busy = false;
            if (!IsDisposed) UpdateActions();
        }
    }

    private async Task RefreshAsync(int page, string? notice = null)
    {
        _status.Text = "Đang tải tài khoản…";
        _grid.DataSource = null;
        _count = 0;
        _access ??= await _api.AccessAsync();
        if (IsDisposed) return;
        if (!_access.Can("accounts.manage"))
        {
            _status.Text = "Bạn không có quyền quản lý tài khoản.";
            return;
        }
        var result = await _api.ListAsync(page, _username);
        if (IsDisposed) return;
        _page = page;
        _count = result.TotalCount;
        _grid.DataSource = result.Items;
        _status.Text = notice ?? (_count == 0 ? "Không tìm thấy tài khoản." : $"Trang {_page} · {_count} tài khoản");
    }

    private async Task EditAsync(AccountAction action)
    {
        if (_busy || Selected is not { } account) return;
        var choice = Prompt(account, action);
        if (choice is null) return;
        await RunAsync(async () =>
        {
            switch (action)
            {
                case AccountAction.AssignRoles: await _api.AssignRolesAsync(account.Id, choice.Value.Roles, choice.Value.Reason); break;
                case AccountAction.Disable: await _api.DisableAsync(account.Id, choice.Value.Reason); break;
                case AccountAction.Enable: await _api.EnableAsync(account.Id, choice.Value.Reason); break;
            }
            if (!IsDisposed)
                await RefreshAsync(_page, action switch
                {
                    AccountAction.AssignRoles => "Đã lưu vai trò. Tài khoản cần đăng nhập lại.",
                    AccountAction.Disable => "Đã khóa tài khoản và hủy phiên đăng nhập.",
                    _ => "Đã mở khóa. Người dùng có thể đăng nhập lại."
                });
        });
    }

    private (string[] Roles, string Reason)? Prompt(ApiAccountWorkspace.Account account, AccountAction action)
    {
        var assignRoles = action == AccountAction.AssignRoles;
        var title = action switch { AccountAction.AssignRoles => "Đổi vai trò", AccountAction.Disable => "Khóa tài khoản", _ => "Mở khóa tài khoản" };
        using var dialog = new Form { Text = title,
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false, Font = Font, Padding = new Padding(16),
            ClientSize = new Size(455, assignRoles ? 295 : 205), BackColor = HrmTheme.Surface };
        var fields = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var target = new Label { Text = account.Username, Width = 405, Height = 24, AutoEllipsis = true, ForeColor = HrmTheme.Navy };
        fields.Controls.Add(target);
        var roles = new CheckedListBox { Width = 398, Height = 98, CheckOnClick = true, AccessibleName = "Vai trò tài khoản" };
        if (assignRoles)
        {
            foreach (var code in RoleCodes) roles.Items.Add(ApiAccountWorkspace.RoleLabel(code), account.Roles.Contains(code));
            fields.Controls.Add(roles);
        }
        else fields.Controls.Add(new Label { Text = action == AccountAction.Enable
            ? "Người dùng có thể đăng nhập lại sau khi mở khóa."
            : "Các phiên đăng nhập của tài khoản sẽ bị hủy.", AutoSize = true });
        var reason = new TextBox { Width = 398, Height = 52, Multiline = true, MaxLength = 500, AccessibleName = "Lý do thực hiện" };
        fields.Controls.AddRange([new Label { Text = "Lý do", AutoSize = true }, reason]);
        var ok = HrmTheme.RegisterAction(assignRoles ? "Lưu vai trò" : title, 119, primary: true);
        var cancel = HrmTheme.RegisterAction("Quay lại", 83);
        ok.DialogResult = DialogResult.OK;
        ok.Enabled = false;
        cancel.DialogResult = DialogResult.Cancel;
        reason.TextChanged += (_, _) => ok.Enabled = !string.IsNullOrWhiteSpace(reason.Text);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 39, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.AddRange([cancel, ok]);
        dialog.Controls.AddRange([fields, buttons]);
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;
        return dialog.ShowDialog(this) == DialogResult.OK
            ? (roles.CheckedIndices.Cast<int>().Select(index => RoleCodes[index]).ToArray(), reason.Text.Trim())
            : null;
    }
}
