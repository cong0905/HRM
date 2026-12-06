using System.Globalization;
using System.Text.Json;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;

namespace HRM.GUI.Forms.Main.TuyenDung;

internal sealed class frmHoSoTuyenDung : Form
{
    private readonly ApiRecruitment _api;
    private readonly RecruitmentSection _section;
    private readonly JsonElement? _previous;
    private readonly List<(RecruitmentField Field, Control Input)> _inputs = [];
    private readonly Button _save = HrmTheme.RegisterAction("Lưu", 84, primary: true);
    private readonly Label _status = new() { Dock = DockStyle.Fill, ForeColor = Color.Firebrick,
        TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Thông báo hồ sơ tuyển dụng" };
    private bool _saving;

    internal frmHoSoTuyenDung(ApiRecruitment api, RecruitmentSection section, JsonElement? previous,
        IReadOnlyDictionary<string, List<RecruitmentOption>> lookups)
    {
        _api = api;
        _section = section;
        _previous = previous;
        Text = previous.HasValue ? $"Chỉnh sửa · {section.Title}" : section.AddLabel;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        ClientSize = new Size(720, 590);
        MinimumSize = new Size(545, 430);
        BackColor = HrmTheme.Surface;
        Padding = new Padding(16);
        var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(0, 0, 12, 8) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 168));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var field in section.Fields)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var row = _inputs.Count;
            var value = previous is { } item ? ApiRecruitment.Text(item, field.Key) : null;
            var editor = CreateEditor(field, value, lookups);
            editor.AccessibleName = field.Label;
            editor.Dock = DockStyle.Top;
            editor.Margin = new Padding(4, 6, 6, 6);
            _inputs.Add((field, editor));
            table.Controls.Add(new Label { Text = field.Label + (field.Required ? " *" : ""), AutoSize = true,
                MaximumSize = new Size(158, 0), ForeColor = HrmTheme.Navy, Margin = new Padding(0, 10, 6, 5) }, 0, row);
            table.Controls.Add(editor, 1, row);
        }
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(table);
        var cancel = HrmTheme.RegisterAction("Hủy", 78);
        cancel.DialogResult = DialogResult.Cancel;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 177, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.AddRange([cancel, _save]);
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 55, Padding = new Padding(0, 10, 0, 0) };
        footer.Controls.AddRange([_status, buttons]);
        Controls.AddRange([scroll, footer]);
        AcceptButton = _save;
        CancelButton = cancel;
        _save.Click += async (_, _) => await SaveAsync();
        FormClosing += (_, e) => e.Cancel = _saving;
    }

    private static Control CreateEditor(RecruitmentField field, string? value,
        IReadOnlyDictionary<string, List<RecruitmentOption>> lookups)
    {
        if (field.Input == RecruitmentInput.Choice)
        {
            var options = field.Lookup is { } key ? lookups[key] : field.Choices!.ToList();
            var editor = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
                AutoCompleteSource = AutoCompleteSource.ListItems, AutoCompleteMode = AutoCompleteMode.SuggestAppend };
            if (!field.Required) editor.Items.Add(new RecruitmentOption(null, "—"));
            editor.Items.AddRange(options.Cast<object>().ToArray());
            var index = editor.Items.Cast<RecruitmentOption>().ToList().FindIndex(option => option.Value == value);
            if (value is not null && index < 0) index = editor.Items.Add(new RecruitmentOption(value, value));
            editor.SelectedIndex = index >= 0 ? index : field.Choices is not null ? 0 : -1;
            return editor;
        }
        if (field.Input is RecruitmentInput.Date or RecruitmentInput.Time)
        {
            var date = field.Input == RecruitmentInput.Time ? DateTime.Now : DateTime.Today;
            if (field.Input == RecruitmentInput.Time &&
                DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var timestamp))
                date = timestamp.LocalDateTime;
            else if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                date = day.ToDateTime(TimeOnly.MinValue);
            return new DateTimePicker { Format = DateTimePickerFormat.Custom,
                CustomFormat = field.Input == RecruitmentInput.Time ? "dd/MM/yyyy HH:mm" : "dd/MM/yyyy",
                ShowCheckBox = !field.Required, Value = date.Year < 1753 ? DateTime.Today : date,
                Checked = field.Required || value is not null };
        }
        if (field.Input == RecruitmentInput.Money &&
            decimal.TryParse(value, CultureInfo.InvariantCulture, out var money))
            value = money.ToString("0.##", CultureInfo.CurrentCulture);
        return new TextBox { Text = value ?? (field.Input == RecruitmentInput.Integer ? "1" : ""),
            MaxLength = field.MaxLength, Multiline = field.Input == RecruitmentInput.Notes,
            Height = field.Input == RecruitmentInput.Notes ? 61 : 25,
            ScrollBars = field.Input == RecruitmentInput.Notes ? ScrollBars.Vertical : ScrollBars.None };
    }

    private async Task SaveAsync()
    {
        if (_saving) return;
        var payload = new Dictionary<string, object?>();
        try
        {
            foreach (var (field, editor) in _inputs)
            {
                var value = ReadValue(field, editor);
                if (field.Required && value is null) throw new FormatException($"Nhập {field.Label.ToLowerInvariant()}.");
                payload[field.Key] = value;
            }
        }
        catch (FormatException error) { _status.Text = error.Message; return; }

        _saving = true;
        _save.Enabled = false;
        _status.Text = "";
        var saved = false;
        try { await _api.SaveAsync(_section.Path, _previous, payload); saved = true; }
        catch (HttpRequestException error) { _status.Text = error.StatusCode.HasValue ? error.Message : "Không kết nối được máy chủ."; }
        catch (TaskCanceledException) { _status.Text = "Máy chủ chưa phản hồi. Hãy kiểm tra danh sách trước khi thử lại."; }
        catch (InvalidOperationException error) { _status.Text = error.Message; }
        finally { _saving = false; _save.Enabled = true; }
        if (saved) DialogResult = DialogResult.OK;
    }

    private static object? ReadValue(RecruitmentField field, Control input)
    {
        if (input is ComboBox choice) return (choice.SelectedItem as RecruitmentOption)?.Value;
        if (input is DateTimePicker date)
        {
            if (!date.Checked) return null;
            return field.Input == RecruitmentInput.Time
                ? new DateTimeOffset(date.Value)
                : DateOnly.FromDateTime(date.Value);
        }
        var text = input.Text.Trim();
        if (text.Length == 0) return null;
        if (field.Input == RecruitmentInput.Integer)
        {
            if (!int.TryParse(text, out var number) || number < 1 || number > field.Maximum)
                throw new FormatException($"{field.Label} phải từ 1 đến {field.Maximum}.");
            return number;
        }
        if (field.Input == RecruitmentInput.Money)
        {
            var limit = field.Key == "score" ? field.Maximum : 9999999999999999m;
            if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out var number) ||
                number < 0 || number > limit || number != decimal.Round(number, 2))
                throw new FormatException($"{field.Label} phải nằm trong giới hạn cho phép và có tối đa 2 chữ số thập phân.");
            return number.ToString(CultureInfo.InvariantCulture);
        }
        return text;
    }
}
