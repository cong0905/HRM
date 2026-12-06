using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;

namespace HRM.GUI.Forms.Main.HieuSuat;

public sealed partial class frmHieuSuat : UserControl
{
    private readonly INhanVienService _nhanVienService;
    private readonly IHieuSuatService _hieuSuatService;

    private Label _lblTitle = null!;
    private TextBox _txtSearch = null!;
    private Label _lblKy = null!;
    private ComboBox _cboKyDanhGia = null!;
    private Button _btnReset = null!;
    private Button _btnKyDanhGia = null!;
    private Button _btnAdd = null!;
    private Button _btnEdit = null!;
    private Button _btnDelete = null!;
    private Button _btnExport = null!;
    private DataGridView _dgv = null!;

    private List<KyDanhGiaDTO> _kyDanhGiaItems = new();
    private bool _isReloadingKy;
    private bool _isLoadingGrid;

    public frmHieuSuat(INhanVienService nhanVienService, IHieuSuatService hieuSuatService)
    {
        _nhanVienService = nhanVienService;
        _hieuSuatService = hieuSuatService;

        Dock = DockStyle.Fill;
        BackColor = HrmTheme.Canvas;
        Load += frmHieuSuat_Load;
    }

    private async void frmHieuSuat_Load(object? sender, EventArgs e)
    {
        Load -= frmHieuSuat_Load;
        BuildLayout();
        WireEvents();
        try
        {
            await ReloadKyDanhGiaAsync();
            await LoadGridAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không tải được hiệu suất", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BuildLayout()
    {
        _lblTitle = UIHelper.CreateModuleTitleLabel("Quản lý hiệu suất", new Point(20, 14));
        _txtSearch = UIHelper.CreateSearchTextBox(Point.Empty, new Size(245, 25), "Tên nhân viên");
        _txtSearch.AccessibleName = "Tìm hiệu suất";
        _txtSearch.Margin = new Padding(0, 5, 14, 0);
        _lblKy = UIHelper.CreateFilterLabel("Kỳ đánh giá", Point.Empty);
        _lblKy.Margin = new Padding(0, 8, 7, 0);
        _cboKyDanhGia = UIHelper.CreateFilterComboBox(Point.Empty, new Size(188, 25));
        _cboKyDanhGia.AccessibleName = "Kỳ đánh giá";
        _cboKyDanhGia.Margin = new Padding(0, 5, 0, 0);

        _btnKyDanhGia = HrmTheme.RegisterAction("Kỳ đánh giá", 101);
        _btnReset = HrmTheme.RegisterAction("Xóa bộ lọc", 92);
        _btnAdd = HrmTheme.RegisterAction("Thêm đánh giá", 114, primary: true);
        _btnEdit = HrmTheme.RegisterAction("Chỉnh sửa", 82);
        _btnDelete = HrmTheme.RegisterAction("Xóa", 59);
        _btnDelete.ForeColor = Color.Firebrick;
        _btnExport = HrmTheme.RegisterAction("Xuất CSV", 83);
        var toolbar = HrmTheme.CreateRegisterToolbar(this, [_txtSearch, _lblKy, _cboKyDanhGia],
            [_btnAdd, _btnEdit, _btnDelete, _btnKyDanhGia, _btnReset, _btnExport]);

        _dgv = UIHelper.CreateStyledDataGridView("dgvHieuSuat");
        _dgv.SetBounds(20, 153, Math.Max(0, Width - 40), Math.Max(0, Height - 173));
        Controls.AddRange([_lblTitle, toolbar, _dgv]);
    }

    internal sealed class LookupItem
    {
        public int Value { get; set; }
        public string Text { get; set; } = string.Empty;
    }
}
