using System.Globalization;

namespace HRM.GUI.Helpers;

internal sealed class VietnameseMonthCalendar : UserControl
{
    private readonly Label _heading = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
    private readonly Button[] _days = new Button[42];
    private readonly DateTime _today = DateTime.UtcNow.AddHours(7).Date;
    private DateTime _month;
    private DateTime _selected;
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    internal VietnameseMonthCalendar()
    {
        DoubleBuffered = true;
        _selected = _today;
        _month = _today.AddDays(1 - _today.Day);
        BackColor = HrmTheme.Surface;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 43));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 43));
        _heading.ForeColor = HrmTheme.Navy;
        _heading.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        var previous = MonthButton("‹", "Tháng trước", -1);
        var next = MonthButton("›", "Tháng sau", 1);
        header.Controls.Add(previous, 0, 0);
        header.Controls.Add(_heading, 1, 0);
        header.Controls.Add(next, 2, 0);
        layout.Controls.Add(header, 0, 0);

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 7, RowCount = 7, Margin = Padding.Empty,
            BackColor = HrmTheme.Tint };
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
        for (var i = 0; i < 6; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 6));
        string[] names = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"];
        for (var column = 0; column < 7; column++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 7));
            grid.Controls.Add(new Label { Text = names[column], Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = HrmTheme.Muted, Margin = Padding.Empty }, column, 0);
        }
        for (var i = 0; i < _days.Length; i++)
        {
            var day = new Button { Dock = DockStyle.Fill, Margin = new Padding(2) };
            day.Click += (_, _) =>
            {
                if (day.Tag is not DateTime date) return;
                _selected = date;
                _month = date.AddDays(1 - date.Day);
                RefreshDays();
            };
            grid.Controls.Add(day, i % 7, i / 7 + 1);
            _days[i] = day;
        }
        layout.Controls.Add(grid, 0, 1);
        Controls.Add(layout);
        RefreshDays();
    }

    private Button MonthButton(string text, string name, int offset)
    {
        var button = new Button { Dock = DockStyle.Fill, Text = text, AccessibleName = name, Margin = new Padding(2) };
        HrmTheme.StyleButton(button);
        button.Click += (_, _) =>
        {
            var date = _month.AddMonths(offset);
            if (date.Year is < 1900 or > 2100) return;
            _month = date;
            RefreshDays();
        };
        return button;
    }

    private void RefreshDays()
    {
        _heading.Text = $"Tháng {_month.Month}/{_month.Year}";
        var first = _month.AddDays(-(((int)_month.DayOfWeek + 6) % 7));
        for (var i = 0; i < _days.Length; i++)
        {
            var date = first.AddDays(i);
            var button = _days[i];
            var selected = date == _selected;
            HrmTheme.StyleButton(button, selected);
            button.FlatAppearance.BorderSize = date == _today && !selected ? 1 : 0;
            button.FlatAppearance.BorderColor = HrmTheme.Blue;
            if (!selected)
            {
                button.BackColor = HrmTheme.Tint;
                button.ForeColor = date.Month == _month.Month ? HrmTheme.Navy : HrmTheme.Muted;
                button.FlatAppearance.MouseOverBackColor = HrmTheme.Line;
            }
            button.Text = date.Day.ToString(CultureInfo.InvariantCulture);
            button.Tag = date;
            button.AccessibleName = date.ToString("dddd, dd/MM/yyyy", Vietnamese);
            button.AccessibleDescription = selected ? "Ngày đã chọn" : date == _today ? "Hôm nay" : null;
        }
    }
}
