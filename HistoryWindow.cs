namespace ColorPicker;

internal sealed class HistoryWindow : Form
{
    private static Color Background => SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(24, 24, 27);
    private static Color Surface => SystemInformation.HighContrast ? SystemColors.Control : Color.FromArgb(39, 39, 42);
    private static Color TextColor => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(250, 250, 250);
    private static Color Border => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(113, 113, 122);
    private readonly ColorHistory history;
    private readonly Func<string, bool> copy;
    private readonly ToolTip tooltips = new();
    private readonly Button clearButton = CreateButton("Clear history");
    private readonly Label status = new() { AutoSize = true, AccessibleRole = AccessibleRole.StatusBar };
    private readonly Panel scroll = new() { AutoScroll = true, Dock = DockStyle.Fill, TabStop = false };
    private readonly TableLayoutPanel rows = new()
    {
        ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top,
    };
    private readonly System.Windows.Forms.Timer statusTimer = new() { Interval = 3000 };

    internal HistoryWindow(ColorHistory history, Func<string, bool> copy)
    {
        this.history = history;
        this.copy = copy;

        Text = "Color History";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(424, 470);
        MinimumSize = new Size(310, 300);
        BackColor = Background;
        ForeColor = TextColor;
        MinimizeBox = false;
        MaximizeBox = false;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        scroll.TabIndex = 0;
        scroll.Controls.Add(rows);
        layout.Controls.Add(scroll, 0, 0);

        var footer = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, TabIndex = 1 };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        status.Dock = DockStyle.Fill;
        status.TextAlign = ContentAlignment.MiddleLeft;
        footer.Controls.Add(status, 0, 0);
        footer.Controls.Add(clearButton, 1, 0);
        layout.Controls.Add(footer, 0, 1);
        Controls.Add(layout);

        clearButton.Click += (_, _) => ClearHistory();
        statusTimer.Tick += (_, _) =>
        {
            statusTimer.Stop();
            status.Text = string.Empty;
        };
        Shown += (_, _) => RefreshHistory();
    }

    internal void RefreshHistory()
    {
        string? focusedColor = null;
        bool focusedCopy = false;
        foreach (TableLayoutPanel row in rows.Controls.OfType<TableLayoutPanel>())
        {
            if (row.ContainsFocus)
            {
                focusedColor = (string?)row.Tag;
                focusedCopy = row.GetControlFromPosition(3, 0)?.Focused == true;
                break;
            }
        }

        Point position = scroll.AutoScrollPosition;
        rows.SuspendLayout();
        try
        {
            while (rows.Controls.Count > 0)
            {
                rows.Controls[0].Dispose();
            }

            rows.RowCount = 0;
            rows.RowStyles.Clear();

            if (history.Pinned.Count == 0 && history.Entries.Count == 0)
            {
                AddText("Pick a color to start your history.");
            }
            else
            {
                AddSection("Pinned colors", history.Pinned, pinned: true);
                AddSection("Recent colors", history.Entries, pinned: false);
            }

            clearButton.Enabled = history.Entries.Count > 0;
        }
        finally
        {
            rows.ResumeLayout();
        }

        scroll.AutoScrollPosition = new Point(-position.X, -position.Y);
        if (focusedColor is not null)
        {
            TableLayoutPanel? row = rows.Controls.OfType<TableLayoutPanel>()
                .FirstOrDefault(item => (string?)item.Tag == focusedColor);
            Control? next = row?.GetControlFromPosition(focusedCopy ? 3 : 2, 0);
            if (next?.Focus() != true)
            {
                SelectNextControl(null, true, true, true, false);
            }
        }
    }

    private void AddSection(string heading, IReadOnlyList<string> colors, bool pinned)
    {
        if (colors.Count == 0)
        {
            return;
        }

        AddText(heading);
        foreach (string hex in colors)
        {
            var row = new TableLayoutPanel
            {
                ColumnCount = 4, RowCount = 1, AutoSize = true, Dock = DockStyle.Fill,
                BackColor = Surface, Margin = new Padding(0, 0, Scale(6), Scale(4)),
                Padding = new Padding(Scale(6)), Tag = hex,
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var swatch = new Panel
            {
                Size = new Size(Scale(20), Scale(20)), Anchor = AnchorStyles.Left, BackColor = ColorTranslator.FromHtml(hex),
                BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(Scale(3), 0, Scale(8), 0), TabStop = false,
            };
            var hexLabel = new Label { Text = hex, AutoSize = true, Anchor = AnchorStyles.Left };
            var pinButton = CreateButton(string.Empty);
            pinButton.AutoSize = false;
            pinButton.Size = new Size(Scale(32), Scale(28));
            pinButton.AccessibleName = $"{(pinned ? "Unpin" : "Pin")} {hex}";
            tooltips.SetToolTip(pinButton, pinned ? "Unpin" : "Pin");
            pinButton.Paint += (_, e) => DrawPin(e.Graphics, pinButton.ClientSize, pinned);
            pinButton.Click += (_, _) => SetPinned(hex, !pinned);
            var copyButton = CreateButton("Copy");
            copyButton.AccessibleName = $"Copy {hex}";
            copyButton.Click += (_, _) =>
            {
                bool copied = copy(hex);
                SetStatus(copied ? $"Copied {hex}" : "Could not copy to the clipboard.", dismiss: copied);
            };

            row.Controls.Add(swatch, 0, 0);
            row.Controls.Add(hexLabel, 1, 0);
            row.Controls.Add(pinButton, 2, 0);
            row.Controls.Add(copyButton, 3, 0);
            AddListItem(row);
        }
    }

    private void AddText(string value) => AddListItem(new Label
    {
        Text = value, AutoSize = true, Margin = new Padding(0, Scale(8), 0, Scale(6)),
    });

    private void AddListItem(Control item)
    {
        int index = rows.RowCount++;
        item.TabIndex = index;
        rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rows.Controls.Add(item, 0, index);
    }

    private void SetPinned(string hex, bool pinned)
    {
        bool saved = pinned ? history.Pin(hex) : history.Unpin(hex);
        RefreshHistory();
        SetStatus(saved ? $"{(pinned ? "Pinned" : "Unpinned")} {hex}" : "Change applied for this session only.", dismiss: saved);
    }

    private void ClearHistory()
    {
        if (MessageBox.Show(this, "Clear all recent colors? Pinned colors will be kept.", Text,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            return;
        }

        bool saved = history.Clear();
        RefreshHistory();
        SelectNextControl(null, true, true, true, false);
        SetStatus(saved ? "Recent colors cleared." : "Recent colors cleared for this session only.", dismiss: saved);
    }

    private void SetStatus(string message, bool dismiss)
    {
        statusTimer.Stop();
        status.Text = message;
        if (dismiss)
        {
            statusTimer.Start();
        }
    }

    private static Button CreateButton(string text)
    {
        var button = new Button { Text = text, AutoSize = true, UseVisualStyleBackColor = false };
        StyleButton(button);
        return button;
    }

    private void DrawPin(Graphics graphics, Size buttonSize, bool pinned)
    {
        float size = Scale(16);
        graphics.TranslateTransform((buttonSize.Width - size) / 2, (buttonSize.Height - size) / 2);
        graphics.ScaleTransform(size / 16, size / 16);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        Point[] outline = [new(5, 2), new(11, 2), new(10, 4), new(10, 7), new(12, 9),
            new(12, 10), new(4, 10), new(4, 9), new(6, 7), new(6, 4)];
        using var pen = new Pen(TextColor, 1.5f) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
        if (pinned)
        {
            using var brush = new SolidBrush(TextColor);
            graphics.FillPolygon(brush, outline);
        }

        graphics.DrawPolygon(pen, outline);
        graphics.DrawLine(pen, 8, 10, 8, 15);
    }

    private static void StyleButton(ButtonBase button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = Surface;
        button.ForeColor = TextColor;
        button.FlatAppearance.BorderColor = Border;
        button.GotFocus += (_, _) => button.FlatAppearance.BorderColor = TextColor;
        button.LostFocus += (_, _) => button.FlatAppearance.BorderColor = Border;
    }

    private int Scale(int value) => LogicalToDeviceUnits(value);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.ThemeTitleBar(Handle);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        RefreshHistory();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            statusTimer.Dispose();
            tooltips.Dispose();
        }

        base.Dispose(disposing);
    }
}
