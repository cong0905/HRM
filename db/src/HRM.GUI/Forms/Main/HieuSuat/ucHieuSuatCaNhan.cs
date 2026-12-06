using System.Globalization;
using System.Text.Json;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;

namespace HRM.GUI.Forms.Main.HieuSuat;

internal sealed class ucHieuSuatCaNhan : UserControl
{
    private const int PageSize = 20;
    private readonly ApiMyPerformance _api;
    private readonly DataGridView _grid = UIHelper.CreateStyledDataGridView("dgvHieuSuatCaNhan");
    private readonly Label _status = new() { Dock = DockStyle.Top, Height = 41, TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = HrmTheme.Navy, AccessibleName = "Trạng thái hiệu suất cá nhân" };
    private readonly Button _reload = HrmTheme.RegisterAction("Tải lại", 82);
    private readonly Button _previous = HrmTheme.RegisterAction("Trang trước", 98);
    private readonly Button _next = HrmTheme.RegisterAction("Trang sau", 86);
    private int _page = 1;
    private long _total;
    private bool _busy;

    internal ucHieuSuatCaNhan(ApiMyPerformance api)
    {
        _api = api;
        Dock = DockStyle.Fill;
        BackColor = HrmTheme.Canvas;
        var title = UIHelper.CreateModuleTitleLabel("Hiệu suất của tôi", new Point(20, 13));
        var toolbar = new FlowLayoutPanel { BackColor = HrmTheme.Surface, Padding = new Padding(10, 6, 0, 0),
            Location = new Point(20, 53), Size = new Size(Math.Max(0, Width - 40), 46), WrapContents = false,
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        toolbar.Controls.AddRange([_reload, _previous, _next]);
        var table = new Panel { BackColor = HrmTheme.Surface, Padding = new Padding(8, 0, 8, 8),
            Bounds = new Rectangle(20, toolbar.Bottom + 12, Math.Max(0, Width - 40), Math.Max(0, Height - toolbar.Bottom - 28)),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        _grid.Dock = DockStyle.Fill;
        _grid.AutoGenerateColumns = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
        _grid.MultiSelect = false;
        Column("PeriodName", "Kỳ đánh giá", 116, wrap: true);
        Column("PeriodDates", "Thời gian", 105, wrap: true);
        Column("TotalScore", "Điểm tổng", 88, "#,0.##");
        Column("KpiScore", "KPI", 54, "#,0.##");
        Column("DeadlineScore", "Đúng hạn", 84, "#,0.##");
        Column("AttendanceScore", "Chuyên cần", 96, "#,0.##");
        Column("CompletionStatus", "Kết quả", 88, wrap: true);
        table.Controls.AddRange([_grid, _status]);
        Controls.AddRange([title, toolbar, table]);
        Load += async (_, _) => await ReadAsync(1);
        _reload.Click += async (_, _) => await ReadAsync(1);
        _previous.Click += async (_, _) => await ReadAsync(_page - 1);
        _next.Click += async (_, _) => await ReadAsync(_page + 1);
    }

    private void Column(string property, string title, float weight, string? format = null, bool wrap = false)
    {
        var column = new DataGridViewTextBoxColumn { DataPropertyName = property, HeaderText = title,
            FillWeight = weight, MinimumWidth = 42, SortMode = DataGridViewColumnSortMode.NotSortable };
        column.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
        column.HeaderCell.Style.Padding = Padding.Empty;
        var headerWidth = TextRenderer.MeasureText(title, _grid.ColumnHeadersDefaultCellStyle.Font).Width;
        column.MinimumWidth = headerWidth + 12;
        column.DefaultCellStyle.Format = format ?? "";
        column.DefaultCellStyle.FormatProvider = CultureInfo.GetCultureInfo("vi-VN");
        column.DefaultCellStyle.NullValue = "—";
        if (wrap) column.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _grid.Columns.Add(column);
    }

    private async Task ReadAsync(int page)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        _reload.Enabled = _previous.Enabled = _next.Enabled = false;
        _status.Text = "Đang tải kết quả hiệu suất…";
        _grid.DataSource = null;
        _total = 0;
        try
        {
            var result = await _api.ReadAsync(page, PageSize);
            if (IsDisposed) return;
            _page = page;
            _total = result.TotalCount;
            _grid.DataSource = result.Items;
            _status.Text = _total > 0 ? $"Trang {_page} · {_total} kết quả từ các kỳ đã chốt"
                : "Chưa có kết quả đánh giá đã chốt.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            if (!IsDisposed)
                _status.Text = ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Forbidden }
                    ? "Tài khoản chưa có quyền xem hiệu suất cá nhân." : "Không tải được hiệu suất. Chọn Tải lại để thử lại.";
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                _reload.Enabled = true;
                _previous.Enabled = _page > 1 && _total > 0;
                _next.Enabled = (long)_page * PageSize < _total;
            }
        }
    }
}
