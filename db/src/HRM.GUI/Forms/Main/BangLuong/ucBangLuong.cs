using System.Globalization;
using System.Reflection;
using System.Text;
using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace HRM.GUI.Forms.Main.BangLuong
{
    public partial class ucBangLuong : UserControl
    {
        private readonly IBangLuongService _bangLuongService;
        private readonly UserSessionDTO? _session;

        /// <summary>Chỉ dành cho WinForms Designer (yêu cầu constructor không tham số).</summary>
        public ucBangLuong() : this(null) { }

        public ucBangLuong(UserSessionDTO? session)
        {
            InitializeComponent();
            Dock = DockStyle.Fill;
            _session = session;
            if (UIHelper.IsDesignTime())
            {
                _bangLuongService = null!;
                return;
            }
            _bangLuongService = Program.ServiceProvider.GetRequiredService<IBangLuongService>();
            Load += async (_, _) => await LoadView();
        }

        private async Task LoadView()
        {
            if (_session == null) return;

            var isAdmin = UIHelper.IsAdmin(_session);
            var canEdit = isAdmin;
            var now = DateTime.Now;

            BackColor = HrmTheme.Canvas;
            var title = isAdmin ? "Quản lý tiền lương" : "Bảng lương của tôi";
            var lblTitle = UIHelper.CreateModuleTitleLabel(title, new Point(20, 13));
            var numThang = new NumericUpDown { Minimum = 1, Maximum = 12, Value = now.Month,
                AccessibleName = "Tháng lương", Width = 54, Margin = new Padding(0, 5, 10, 0) };
            var numNam = new NumericUpDown { Minimum = 2000, Maximum = 2100, Value = now.Year, ThousandsSeparator = false,
                AccessibleName = "Năm lương", Width = 70, Margin = new Padding(0, 5, 12, 0) };
            Label PeriodLabel(string text) => new() { Text = text, AutoSize = true, ForeColor = HrmTheme.Muted, Margin = new Padding(0, 8, 5, 0) };
            var btnTinh = HrmTheme.RegisterAction("Tính lương tháng", 128, primary: true, visible: canEdit);
            var btnReload = HrmTheme.RegisterAction("Tải lại", 70);
            var btnExportCsv = HrmTheme.RegisterAction("Xuất CSV kỳ", 101);
            var toolbar = HrmTheme.CreateRegisterToolbar(this,
                [PeriodLabel("Tháng"), numThang, PeriodLabel("Năm"), numNam],
                [btnTinh, btnReload, btnExportCsv]);

            var metrics = HrmTheme.CreateMetrics(["Tổng thực nhận", "Nhân viên tính lương", "Tổng khấu trừ", "Kỳ lương"], out var values);
            metrics.SetBounds(20, toolbar.Bottom + 12, Math.Max(0, Width - 40), 73);
            metrics.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            var registerTop = metrics.Bottom + 15;
            var register = new Panel { BackColor = HrmTheme.Surface,
                Bounds = new Rectangle(20, registerTop, Math.Max(0, Width - 40), Math.Max(0, Height - registerTop - 18)),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            var search = new TextBox { PlaceholderText = "Tìm theo tên hoặc mã nhân viên", AccessibleName = "Tìm trong bảng lương",
                Location = new Point(12, 9), Width = 235, Visible = isAdmin };
            var rowCount = new Label { Text = "Đang tải bảng lương…", ForeColor = HrmTheme.Muted,
                Location = new Point(isAdmin ? 260 : 12, 12), AutoSize = true };
            var tableHeader = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = HrmTheme.Tint };
            tableHeader.Controls.AddRange([search, rowCount]);
            var breakdown = new Panel { Dock = DockStyle.Right, Width = 227, Padding = new Padding(12), BackColor = HrmTheme.Canvas };
            var breakdownLayout = new TableLayoutPanel { Dock = DockStyle.Top, Height = 228, RowCount = 4, ColumnCount = 1,
                BackColor = HrmTheme.Surface, Padding = new Padding(12) };
            breakdownLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            breakdownLayout.Controls.Add(new Label { Text = "Cơ cấu kỳ lương", ForeColor = HrmTheme.Navy,
                Font = new Font("Segoe UI", 11, FontStyle.Bold), Dock = DockStyle.Fill }, 0, 0);
            string[] breakdownLabels = ["Thu nhập trước khấu trừ", "Khấu trừ", "Thực nhận"];
            var amounts = new Label[breakdownLabels.Length];
            for (var i = 0; i < breakdownLabels.Length; ++i)
            {
                breakdownLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / breakdownLabels.Length));
                var entry = new Label { Text = $"{breakdownLabels[i]}\r\n—", Dock = DockStyle.Fill, BackColor = HrmTheme.Tint,
                    ForeColor = HrmTheme.Navy, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(7, 0, 4, 0),
                    Margin = new Padding(0, 0, 0, 7) };
                amounts[i] = entry;
                breakdownLayout.Controls.Add(entry, 0, i + 1);
            }
            breakdown.Controls.Add(breakdownLayout);
            register.SizeChanged += (_, _) => breakdown.Visible = isAdmin && register.Width >= 930;
            breakdown.Visible = isAdmin && register.Width >= 930;

            List<BangLuongDTO>? currentList = null;

            var dgv = UIHelper.CreateStyledDataGridView("dgvBangLuong");
            if (canEdit)
            {
                dgv.ReadOnly = false;
                dgv.SelectionMode = DataGridViewSelectionMode.CellSelect;
                dgv.EditMode = DataGridViewEditMode.EditOnEnter;
            }
            dgv.Dock = DockStyle.Fill;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;

            dgv.DataBindingComplete += (_, _) =>
            {
                foreach (DataGridViewColumn col in dgv.Columns)
                {
                    col.ReadOnly = true;
                    switch (col.DataPropertyName)
                    {
                        case "MaBangLuong": col.HeaderText = "Mã BL"; col.Visible = false; break;
                        case "MaNhanVien": col.HeaderText = "Mã NV"; col.Visible = isAdmin; break;
                        case "TenNhanVien": col.HeaderText = "Nhân viên"; col.MinimumWidth = 140; break;
                        case "Thang": col.HeaderText = "Tháng"; break;
                        case "Nam": col.HeaderText = "Năm"; break;
                        case "LuongCoBan": col.HeaderText = "Lương cơ bản"; col.DefaultCellStyle.Format = "N0"; break;
                        case "DiemHieuSuat":
                        case "HeSoLuongHieuSuat":
                            col.Visible = false;
                            break;
                        case "LuongCoBanSauHieuSuat":
                            col.Visible = false;
                            break;
                        case "TongPhuCap": col.HeaderText = "Phụ cấp"; col.DefaultCellStyle.Format = "N0"; break;
                        case "SoNgayLamViec": col.HeaderText = "Ngày công"; break;
                        case "SoGioLamThem": col.HeaderText = "Giờ làm thêm"; col.DefaultCellStyle.Format = "N2"; break;
                        case "TienLamThem": col.HeaderText = "Tiền làm thêm"; col.DefaultCellStyle.Format = "N0"; break;
                        case "TongThuong": col.HeaderText = "Thưởng "; col.DefaultCellStyle.Format = "N0"; break;
                        case "TongPhat": col.HeaderText = "Phạt "; col.DefaultCellStyle.Format = "N0"; break;
                        case "BHXH": col.HeaderText = "BHXH"; col.DefaultCellStyle.Format = "N0"; break;
                        case "BHYT": col.HeaderText = "BHYT"; col.DefaultCellStyle.Format = "N0"; break;
                        case "BHTN": col.HeaderText = "BHTN"; col.DefaultCellStyle.Format = "N0"; break;
                        case "ThueTNCN": col.HeaderText = "Thuế TNCN"; col.DefaultCellStyle.Format = "N0"; break;
                        case "TongThuNhap": col.HeaderText = "Tổng thu nhập"; col.DefaultCellStyle.Format = "N0"; break;
                        case "TongKhauTru": col.HeaderText = "Tổng khấu trừ"; col.DefaultCellStyle.Format = "N0"; break;
                        case "LuongThucNhan":
                            col.HeaderText = "Thực nhận";
                            col.DefaultCellStyle.Format = "N0";
                            col.DefaultCellStyle.Font = new Font("Segoe UI Semibold", 10, FontStyle.Bold);
                            break;
                        case "NgayTinhLuong": col.HeaderText = "Ngày tính"; col.DefaultCellStyle.Format = "dd/MM/yyyy HH:mm"; break;
                        case "TrangThai":
                        case "ThucNhanThuongPhat":
                            col.Visible = false;
                            break;
                        default:
                            col.Visible = false;
                            break;
                    }

                    if (canEdit && col.DataPropertyName is "BHXH" or "BHYT" or "BHTN" or "ThueTNCN")
                        col.ReadOnly = false;
                }
            };

            var savingGrid = false;
            var loadRevision = 0;
            int loadedMonth = 0, loadedYear = 0;

            dgv.CellEndEdit += async (_, e) =>
            {
                if (!canEdit || savingGrid || e.RowIndex < 0) return;
                var prop = dgv.Columns[e.ColumnIndex].DataPropertyName;
                if (prop is not ("BHXH" or "BHYT" or "BHTN" or "ThueTNCN")) return;
                if (dgv.Rows[e.RowIndex].DataBoundItem is not BangLuongDTO dto) return;

                decimal CellValue(string name)
                {
                    foreach (DataGridViewColumn c in dgv.Columns)
                    {
                        if (c.DataPropertyName != name) continue;
                        return BangLuongFormat.ParseMoney(dgv.Rows[e.RowIndex].Cells[c.Index].Value);
                    }
                    return 0m;
                }

                savingGrid = true;
                try
                {
                    await _bangLuongService.CapNhatKhoanKhauTruVaTinhLaiAsync(
                        dto.MaBangLuong,
                        CellValue("BHXH"),
                        CellValue("BHYT"),
                        CellValue("BHTN"),
                        CellValue("ThueTNCN"));
                    await ReloadAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Không lưu được thay đổi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    await ReloadAsync();
                }
                finally
                {
                    savingGrid = false;
                }
            };

            void DisplayList()
            {
                if (currentList is null || IsDisposed || Disposing) return;
                var keyword = search.Text.Trim();
                var filtered = string.IsNullOrWhiteSpace(keyword) ? currentList
                    : currentList.Where(row => row.TenNhanVien?.Contains(keyword, StringComparison.CurrentCultureIgnoreCase) == true ||
                                                row.MaNhanVien.ToString().Contains(keyword, StringComparison.Ordinal)).ToList();
                dgv.DataSource = filtered;
                rowCount.Text = $"Hiển thị {filtered.Count:N0} / {currentList.Count:N0} dòng";
            }
            search.TextChanged += (_, _) => DisplayList();

            async Task ReloadAsync()
            {
                var revision = ++loadRevision;
                var thang = (int)numThang.Value;
                var nam = (int)numNam.Value;
                btnExportCsv.Enabled = false;
                if (currentList is null || thang != loadedMonth || nam != loadedYear)
                {
                    currentList = null;
                    dgv.DataSource = null;
                    values[0].Text = values[1].Text = values[2].Text = "—";
                    values[3].Text = $"{thang:00}/{nam}";
                    for (var i = 0; i < amounts.Length; ++i)
                        amounts[i].Text = $"{breakdownLabels[i]}\r\n—";
                    rowCount.Text = "Đang tải bảng lương…";
                }
                try
                {
                    var list = await _bangLuongService.GetBangLuongAsync(thang, nam, isAdmin, _session.MaNhanVien);
                    if (IsDisposed || Disposing || revision != loadRevision) return;
                    loadedMonth = thang;
                    loadedYear = nam;
                    currentList = list;
                    string Money(IEnumerable<decimal?> amounts)
                    {
                        var known = amounts.Where(amount => amount.HasValue).ToArray();
                        return known.Length == 0 ? "—" : $"{known.Sum():N0} ₫";
                    }
                    values[0].Text = Money(list.Select(row => row.LuongThucNhan));
                    values[1].Text = list.Select(row => row.MaNhanVien).Distinct().Count().ToString("N0");
                    values[2].Text = Money(list.Select(row => row.TongKhauTru));
                    values[3].Text = $"{thang:00}/{nam}";
                    amounts[0].Text = $"{breakdownLabels[0]}\r\n{Money(list.Select(row => row.TongThuNhap))}";
                    amounts[1].Text = $"{breakdownLabels[1]}\r\n{values[2].Text}";
                    amounts[2].Text = $"{breakdownLabels[2]}\r\n{values[0].Text}";
                    DisplayList();
                    btnExportCsv.Enabled = list.Count > 0;
                }
                catch (Exception ex)
                {
                    if (IsDisposed || Disposing || revision != loadRevision) return;
                    rowCount.Text = "Không tải được bảng lương";
                    MessageBox.Show($"Lỗi tải bảng lương: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }

            btnReload.Click += async (_, _) => await ReloadAsync();
            btnExportCsv.Click += (_, _) =>
            {
                var thang = (int)numThang.Value;
                var nam = (int)numNam.Value;
                BangLuongCsvExporter.Export(currentList, isAdmin, thang, nam);
            };
            void OnThangNamChanged(object? s, EventArgs e) => _ = ReloadAsync();
            numThang.ValueChanged += OnThangNamChanged;
            numNam.ValueChanged += OnThangNamChanged;

            btnTinh.Click += async (_, _) =>
            {
                if (!canEdit) return;
                var thang = (int)numThang.Value;
                var nam = (int)numNam.Value;
                if (MessageBox.Show(
                        $"Tính lại lương cho mọi nhân viên đang làm việc — tháng {thang}/{nam}?\n"
                        + "Lương theo hệ số hiệu suất; thưởng/phạt tự động (điểm ≥100 thưởng, <100 phạt).\n"
                        + "BHXH/BHYT/BHTN/thuế đã nhập sẽ được giữ.",
                        "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
                try
                {
                    var n = await _bangLuongService.TinhVaLuuBangLuongThangAsync(thang, nam);
                    MessageBox.Show($"Đã tính và lưu {n} bản ghi.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await ReloadAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            Controls.Add(lblTitle);
            Controls.Add(toolbar);
            Controls.Add(metrics);
            register.Controls.Add(dgv);
            register.Controls.Add(breakdown);
            register.Controls.Add(tableHeader);
            Controls.Add(register);

            await ReloadAsync();
        }
    }

    /// <summary>Hàm parse số tiền cho lưới Bảng lương — tách ra để ucThuongPhat dùng chung.</summary>
    internal static class BangLuongFormat
    {
        public static decimal ParseMoney(object? v)
        {
            if (v == null || Convert.IsDBNull(v)) return 0m;
            if (v is decimal d) return d;
            var s = Convert.ToString(v, CultureInfo.CurrentCulture)?.Replace("\u00A0", "").Trim();
            if (string.IsNullOrEmpty(s)) return 0m;
            if (decimal.TryParse(s, NumberStyles.Number, CultureInfo.CurrentCulture, out var x)) return x;
            if (decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out x)) return x;
            return 0m;
        }
    }

    internal static class BangLuongCsvExporter
    {
        private static readonly (string Property, string Header)[] Columns =
        {
            ("MaNhanVien", "Mã NV"),
            ("TenNhanVien", "Nhân viên"),
            ("Thang", "Tháng"),
            ("Nam", "Năm"),
            ("LuongCoBan", "Lương cơ bản"),
            ("TongPhuCap", "Phụ cấp"),
            ("SoNgayLamViec", "Ngày công"),
            ("SoGioLamThem", "Giờ làm thêm"),
            ("TienLamThem", "Tiền làm thêm"),
            ("TongThuong", "Thưởng"),
            ("TongPhat", "Phạt"),
            ("BHXH", "BHXH"),
            ("BHYT", "BHYT"),
            ("BHTN", "BHTN"),
            ("ThueTNCN", "Thuế TNCN"),
            ("TongThuNhap", "Tổng thu nhập"),
            ("TongKhauTru", "Tổng khấu trừ"),
            ("LuongThucNhan", "Thực nhận"),
            ("NgayTinhLuong", "Ngày tính")
        };

        public static void Export(IReadOnlyList<BangLuongDTO>? data, bool includeMaNv, int thang, int nam)
        {
            try
            {
                if (data == null || data.Count == 0)
                {
                    MessageBox.Show("Không có dữ liệu để xuất. Hãy tải bảng lương trước.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using var sfd = new SaveFileDialog
                {
                    Filter = "CSV (*.csv)|*.csv",
                    FileName = $"BangLuong_{thang:D2}_{nam}.csv",
                    Title = "Lưu bảng lương CSV"
                };
                if (sfd.ShowDialog() != DialogResult.OK) return;

                var cols = Columns.Where(c => includeMaNv || c.Property != "MaNhanVien").ToArray();
                var props = cols.ToDictionary(
                    c => c.Property,
                    c => typeof(BangLuongDTO).GetProperty(c.Property, BindingFlags.Public | BindingFlags.Instance)
                        ?? throw new InvalidOperationException($"Thuộc tính {c.Property} không tồn tại."));

                using var writer = new StreamWriter(sfd.FileName, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                writer.WriteLine(string.Join(",", cols.Select(c => EscapeCsv(c.Header))));

                foreach (var row in data)
                {
                    var cells = cols.Select(c => EscapeCsv(FormatValue(props[c.Property].GetValue(row))));
                    writer.WriteLine(string.Join(",", cells));
                }

                MessageBox.Show($"Đã xuất {data.Count} dòng.\n{sfd.FileName}", "Xuất CSV",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi xuất CSV: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string FormatValue(object? value)
        {
            if (value == null) return string.Empty;
            return value switch
            {
                DateTime dt => dt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
                decimal d => d.ToString(CultureInfo.InvariantCulture),
                double d => d.ToString(CultureInfo.InvariantCulture),
                float f => f.ToString(CultureInfo.InvariantCulture),
                _ => value.ToString() ?? string.Empty
            };
        }

        private static string EscapeCsv(string s)
        {
            if (s.Contains('"') || s.Contains(',') || s.Contains('\n') || s.Contains('\r'))
            {
                s = s.Replace("\"", "\"\"");
                return '"' + s + '"';
            }
            return s;
        }
    }
}
