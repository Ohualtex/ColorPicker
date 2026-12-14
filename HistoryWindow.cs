namespace ColorPicker;

internal sealed class HistoryWindow : Form
{
    private static Color Background => SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(24, 24, 27);
    private static Color Surface => SystemInformation.HighContrast ? SystemColors.Control : Color.FromArgb(39, 39, 42);
    private static Color TextColor => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(250, 250, 250);
    private static Color Border => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(113, 113, 122);
    private static Color Accent => SystemInformation.HighContrast ? SystemColors.Highlight : Color.FromArgb(109, 40, 217);

    private readonly ColorHistory history;
    private readonly Func<string, bool> copy;
    private readonly RadioButton allFilter = CreateFilter("All");
    private readonly RadioButton pinnedFilter = CreateFilter("Pinned");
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

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var filters = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, TabIndex = 0 };
        allFilter.Checked = true;
        filters.Controls.AddRange([allFilter, pinnedFilter]);
        layout.Controls.Add(filters, 0, 0);

        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        scroll.TabIndex = 1;
        scroll.Controls.Add(rows);
        layout.Controls.Add(scroll, 0, 1);

        var footer = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, TabIndex = 2 };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        status.Dock = DockStyle.Fill;
        status.TextAlign = ContentAlignment.MiddleLeft;
        footer.Controls.Add(status, 0, 0);
        footer.Controls.Add(clearButton, 1, 0);
        layout.Controls.Add(footer, 0, 2);
        Controls.Add(layout);

        allFilter.CheckedChanged += (_, _) => FilterChanged(allFilter);
        pinnedFilter.CheckedChanged += (_, _) => FilterChanged(pinnedFilter);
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

            if (pinnedFilter.Checked && history.Pinned.Count == 0)
            {
                AddText("No pinned colors yet.");
            }
            else if (history.Pinned.Count == 0 && history.Entries.Count == 0)
            {
                AddText("Pick a color to start your history.");
            }
            else
            {
                AddSection("Pinned colors", history.Pinned, pinned: true);
                if (allFilter.Checked)
                {
                    AddSection("Recent colors", history.Entries, pinned: false);
                }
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
            (next ?? (pinnedFilter.Checked ? pinnedFilter : allFilter)).Focus();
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
            var pinButton = CreateButton(pinned ? "Unpin" : "Pin");
            pinButton.AccessibleName = $"{pinButton.Text} {hex}";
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

    private void FilterChanged(RadioButton filter)
    {
        if (filter.Checked)
        {
            scroll.AutoScrollPosition = Point.Empty;
            RefreshHistory();
        }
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
        (pinnedFilter.Checked ? pinnedFilter : allFilter).Focus();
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

    private static RadioButton CreateFilter(string text)
    {
        var filter = new RadioButton { Text = text, Appearance = Appearance.Button, AutoSize = true, UseVisualStyleBackColor = false };
        StyleButton(filter);
        filter.CheckedChanged += (_, _) =>
        {
            filter.BackColor = filter.Checked ? Accent : Surface;
            filter.ForeColor = filter.Checked && SystemInformation.HighContrast ? SystemColors.HighlightText : TextColor;
        };
        return filter;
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
        }

        base.Dispose(disposing);
    }
}
