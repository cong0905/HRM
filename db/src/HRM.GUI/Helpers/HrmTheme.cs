namespace HRM.GUI.Helpers;

internal static class HrmTheme
{
    internal static readonly Color Navy = Color.FromArgb(15, 23, 42);
    internal static readonly Color Blue = Color.FromArgb(37, 99, 235);
    internal static readonly Color Canvas = Color.FromArgb(241, 245, 249);
    internal static readonly Color Surface = Color.White;
    internal static readonly Color Ink = Color.FromArgb(15, 23, 42);
    internal static readonly Color Muted = Color.FromArgb(100, 116, 139);
    internal static readonly Color Line = Color.FromArgb(226, 232, 240);
    internal static readonly Color Tint = Color.FromArgb(238, 242, 253);
    internal static readonly Color NavigationHover = Color.FromArgb(30, 41, 59);
    internal static readonly Color NavigationSelected = Color.FromArgb(30, 64, 175);
    private static readonly Font IconFont = new("Segoe MDL2 Assets", 11f);
    private static readonly Dictionary<(string Glyph, Color Color), Bitmap> Icons = new();

    internal static Bitmap Icon(string glyph, Color color)
    {
        if (Icons.TryGetValue((glyph, color), out var image)) return image;
        image = new Bitmap(21, 21);
        using var graphics = Graphics.FromImage(image);
        graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var brush = new SolidBrush(color);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        graphics.DrawString(glyph, IconFont, brush, new Rectangle(0, 0, image.Width, image.Height), format);
        Icons.Add((glyph, color), image);
        return image;
    }

    internal static void StyleButton(Button button, bool primary = false)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.BackColor = primary ? Blue : Surface;
        button.ForeColor = primary ? Surface : Navy;
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        button.FlatAppearance.BorderColor = Line;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(29, 78, 216) : Tint;
        button.Cursor = Cursors.Hand;
    }

    internal static void Round(Control control, int radius)
    {
        void ResizeRegion()
        {
            if (control.Width < radius * 2 || control.Height < radius * 2) return;
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            path.AddRoundedRectangle(control.ClientRectangle, new Size(radius, radius));
            var previous = control.Region;
            control.Region = new Region(path);
            previous?.Dispose();
        }
        control.SizeChanged += (_, _) => ResizeRegion();
        ResizeRegion();
    }

    internal static Panel CreateRegisterToolbar(Control host, Control[] filters, Control[] actions)
    {
        var panel = new Panel { Location = new Point(20, 54), Size = new Size(Math.Max(0, host.Width - 40), 88),
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, BackColor = Surface, Padding = new Padding(10, 4, 10, 4) };
        var filtersRow = CreateRow(DockStyle.Top);
        filtersRow.Controls.AddRange(filters);
        var actionsRow = CreateRow(DockStyle.Bottom);
        actionsRow.Controls.AddRange(actions);
        panel.Controls.AddRange([actionsRow, filtersRow]);
        return panel;

        static FlowLayoutPanel CreateRow(DockStyle position) => new()
        {
            Dock = position, Height = 37, Padding = new Padding(0, 2, 0, 0), WrapContents = false
        };
    }

    internal static Button RegisterAction(string text, int width, bool primary = false, bool visible = true)
    {
        var button = new Button { Text = text, Width = width, Height = 32, Visible = visible,
            Margin = new Padding(0, 0, 8, 0) };
        StyleButton(button, primary);
        return button;
    }

    internal static TableLayoutPanel CreateMetrics(string[] titles, out Label[] values)
    {
        var grid = new TableLayoutPanel { ColumnCount = titles.Length, RowCount = 1, Margin = Padding.Empty };
        var numberLabels = new Label[titles.Length];
        for (var i = 0; i < titles.Length; i++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / titles.Length));
            var card = new TableLayoutPanel { ColumnCount = 1, RowCount = 2, Padding = new Padding(12, 6, 10, 7),
                Dock = DockStyle.Fill, BackColor = Surface, Margin = new Padding(0, 0, i == titles.Length - 1 ? 0 : 10, 0) };
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            card.Controls.Add(new Label { Text = titles[i], Dock = DockStyle.Fill, ForeColor = Muted,
                Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            var value = new Label { AccessibleName = titles[i], Text = "—", ForeColor = Navy,
                Font = new Font("Segoe UI", 15, FontStyle.Bold), Dock = DockStyle.Fill, AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty };
            card.Controls.Add(value, 0, 1);
            grid.Controls.Add(card, i, 0);
            numberLabels[i] = value;
        }
        values = numberLabels;
        return grid;
    }
}
