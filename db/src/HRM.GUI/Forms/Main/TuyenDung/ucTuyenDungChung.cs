using System.Globalization;
using System.Text.Json;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Main.TuyenDung;

internal sealed class ucTuyenDungChung : UserControl
{
    private readonly ApiRecruitment _api;
    private readonly RecruitmentSection _section;
    private readonly DataGridView _grid;
    private readonly Button _add;
    private readonly Button _edit = HrmTheme.RegisterAction("Chỉnh sửa", 94);
    private readonly Button _delete = HrmTheme.RegisterAction("Xóa", 65);
    private readonly Button _hire = HrmTheme.RegisterAction("Chuyển thành nhân viên", 162);
    private readonly Button _resume = HrmTheme.RegisterAction("Mở CV", 72);
    private readonly Button _find = HrmTheme.RegisterAction("Tìm kiếm", 88, primary: true);
    private readonly Button _previous = HrmTheme.RegisterAction("Trang trước", 91);
    private readonly Button _next = HrmTheme.RegisterAction("Trang sau", 90);
    private readonly TextBox _search = new() { Width = 200, MaxLength = 100, PlaceholderText = "Nhập từ khóa",
        Margin = new Padding(0, 5, 8, 0), AccessibleName = "Tìm hồ sơ tuyển dụng" };
    private readonly Label _status = new() { Dock = DockStyle.Top, Height = 40, ForeColor = HrmTheme.Navy,
        TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Trạng thái tuyển dụng chung", AutoEllipsis = true };
    private readonly Dictionary<string, List<RecruitmentOption>> _lookups = [];
    private long _count;
    private int _page = 1;
    private string _term = "";
    private bool _busy;
    private bool _loaded;
    private bool _canHire;
    internal string SectionTitle => _section.Title;

    internal ucTuyenDungChung(HrmApiSession session, RecruitmentSection section)
    {
        _api = new(session);
        _section = section;
        _add = HrmTheme.RegisterAction(section.AddLabel, 125, primary: true);
        _grid = UIHelper.CreateStyledDataGridView(section.GridName);
        Dock = DockStyle.Fill;
        BackColor = HrmTheme.Canvas;
        var title = UIHelper.CreateModuleTitleLabel(section.Title, new Point(20, 14));
        var toolbar = HrmTheme.CreateRegisterToolbar(this, [_search, _find, _previous, _next],
            [_add, _edit, _delete, _hire, _resume]);
        var list = new Panel { BackColor = HrmTheme.Surface,
            Bounds = new Rectangle(20, toolbar.Bottom + 12, Math.Max(0, Width - 40), Math.Max(0, Height - toolbar.Bottom - 30)),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        _grid.Dock = DockStyle.Fill;
        _grid.MultiSelect = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        _grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;
        foreach (var key in section.Columns)
        {
            var field = section.Fields.Single(field => field.Key == key);
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = key, HeaderText = field.Label,
                FillWeight = key is "title" or "fullName" ? 145 : 96, SortMode = DataGridViewColumnSortMode.NotSortable });
        }
        list.Controls.AddRange([_grid, _status]);
        Controls.AddRange([title, toolbar, list]);

        _find.Click += async (_, _) => await SearchAsync();
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await SearchAsync();
        };
        _previous.Click += async (_, _) => await RunAsync(() => RefreshAsync(_page - 1));
        _next.Click += async (_, _) => await RunAsync(() => RefreshAsync(_page + 1));
        _add.Click += async (_, _) => await RunAsync(() => EditAsync(null));
        _edit.Click += async (_, _) => { if (Selected is { } row) await RunAsync(() => EditAsync(row)); };
        _delete.Click += async (_, _) => await RunAsync(RemoveAsync);
        _hire.Click += async (_, _) => await RunAsync(OpenEmployeeFormAsync);
        _resume.Click += (_, _) => OpenResume();
        _grid.SelectionChanged += (_, _) => UpdateActions();
        _grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && _edit.Enabled && Selected is { } row) await RunAsync(() => EditAsync(row));
        };
        Load += async (_, _) => await RunAsync(async () =>
        {
            if (section == RecruitmentSection.Candidates)
                _canHire = (await session.ReadAccessAsync()).Can("employees.manage");
            if (!IsDisposed) await RefreshAsync(1);
        });
        UpdateActions();
    }

    private JsonElement? Selected => _grid.CurrentRow?.Tag is JsonElement row ? row : null;

    private Uri? SelectedResume => Selected is { } row &&
        Uri.TryCreate(ApiRecruitment.Text(row, "resumeUrl"), UriKind.Absolute, out var uri) &&
        uri.Scheme is "https" or "http" && string.IsNullOrEmpty(uri.UserInfo) ? uri : null;

    private void UpdateActions()
    {
        _add.Enabled = _loaded && !_busy;
        _edit.Enabled = _delete.Enabled = _loaded && !_busy && Selected is { } selected &&
            !(_section == RecruitmentSection.Candidates && ApiRecruitment.Text(selected, "status") == "employed");
        _find.Enabled = _search.Enabled = !_busy;
        _previous.Enabled = !_busy && _page > 1;
        _next.Enabled = !_busy && _page * 20L < _count;
        _hire.Visible = _section == RecruitmentSection.Candidates && _canHire;
        _hire.Enabled = !_busy && Selected is { } item && ApiRecruitment.Text(item, "status") == "hired";
        _resume.Visible = _section == RecruitmentSection.Candidates;
        _resume.Enabled = !_busy && SelectedResume is not null;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        UpdateActions();
        try { await action(); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or JsonException)
        {
            if (!IsDisposed) _status.Text = ex is HttpRequestException { StatusCode: not null } http
                ? http.Message : "Không tải hoặc lưu được dữ liệu tuyển dụng.";
        }
        finally
        {
            _busy = false;
            if (!IsDisposed) UpdateActions();
        }
    }

    private Task SearchAsync() => RunAsync(async () =>
    {
        _term = _search.Text.Trim();
        await RefreshAsync(1);
    });

    private async Task ReadLookupsAsync(bool refresh = false)
    {
        foreach (var field in _section.Fields.Where(field => field.Lookup is not null))
        {
            var path = field.Lookup!;
            if (!refresh && _lookups.ContainsKey(path)) continue;
            var rows = await _api.AllAsync(path);
            _lookups[path] = rows.Select(row => new RecruitmentOption(ApiRecruitment.Text(row, "id"),
                ApiRecruitment.Text(row, field.LookupLabel!) ?? "—")).ToList();
            if (IsDisposed) return;
        }
    }

    private async Task RefreshAsync(int page, string? notice = null)
    {
        _loaded = false;
        _count = 0;
        _grid.Rows.Clear();
        _status.Text = "Đang tải dữ liệu…";
        await ReadLookupsAsync();
        if (IsDisposed) return;
        var result = await _api.ListAsync(_section.Path, page, 20, _term);
        if (IsDisposed) return;
        _page = page;
        _count = result.TotalCount;
        foreach (var item in result.Items)
        {
            var index = _grid.Rows.Add(_section.Columns
                .Select(key => (object)Display(item, _section.Fields.Single(field => field.Key == key))).ToArray());
            _grid.Rows[index].Tag = item;
        }
        _loaded = true;
        _status.Text = notice ?? (_count == 0 ? "Không tìm thấy hồ sơ." : $"Trang {_page} · {_count} hồ sơ");
    }

    private string Display(JsonElement row, RecruitmentField field)
    {
        var value = ApiRecruitment.Text(row, field.Key);
        if (value is null) return "—";
        if (_section == RecruitmentSection.Candidates && field.Key == "status" && value == "employed") return "Đã đi làm";
        if (field.Lookup is { } key)
            return _lookups[key].FirstOrDefault(option => option.Value == value)?.Label ?? "Hồ sơ đã lưu";
        if (field.Choices is not null) return field.Choices.FirstOrDefault(option => option.Value == value)?.Label ?? value;
        if (field.Input == RecruitmentInput.Date && DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date)) return date.ToString("dd/MM/yyyy");
        if (field.Input == RecruitmentInput.Time && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var time)) return time.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
        return value;
    }

    private async Task EditAsync(JsonElement? item)
    {
        await ReadLookupsAsync(refresh: true);
        if (IsDisposed) return;
        using var editor = new frmHoSoTuyenDung(_api, _section, item, _lookups);
        if (editor.ShowDialog(this) == DialogResult.OK && !IsDisposed)
            await RefreshAsync(_page, "Đã lưu hồ sơ.");
    }

    private async Task RemoveAsync()
    {
        if (Selected is not { } item || MessageBox.Show(this, "Xóa hồ sơ đã chọn?", "Xác nhận xóa",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        await _api.RemoveAsync(_section.Path, item);
        if (!IsDisposed) await RefreshAsync(1, "Đã xóa hồ sơ.");
    }

    private async Task OpenEmployeeFormAsync()
    {
        if (Selected is not { } candidate || ApiRecruitment.Text(candidate, "status") != "hired") return;
        if (!Guid.TryParse(ApiRecruitment.Text(candidate, "id"), out var id) ||
            ApiRecruitment.Text(candidate, "rowVersion") is not { Length: > 0 } version)
        {
            _status.Text = "Hãy tải lại danh sách trước khi chuyển ứng viên.";
            return;
        }
        using var form = Program.ServiceProvider.GetRequiredService<frmThemNhanVien>();
        form.CandidateOrigin = (id, version);
        form.UngVienTruocDo = new HRM.Domain.Entities.UngVien
        {
            HoTen = ApiRecruitment.Text(candidate, "fullName") ?? "",
            Email = ApiRecruitment.Text(candidate, "email"),
            SoDienThoai = ApiRecruitment.Text(candidate, "phone")
        };
        if (form.ShowDialog(this) == DialogResult.OK && !IsDisposed)
            await RefreshAsync(_page, "Đã chuyển ứng viên thành nhân viên.");
    }

    private void OpenResume()
    {
        if (SelectedResume is not { } uri || MessageBox.Show(this, $"Mở CV từ {uri.Host} trong trình duyệt?",
            "Mở CV", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { _status.Text = "Không mở được trình duyệt."; }
    }
}
