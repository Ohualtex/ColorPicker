namespace ColorPicker;

internal sealed class PreviewWindow : Form
{
    private Color? sample;

    internal PreviewWindow()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = SystemColors.Window;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int toolWindow = 0x00000080;
            const int noActivate = 0x08000000;
            var parameters = base.CreateParams;
            parameters.ExStyle |= toolWindow | noActivate;
            return parameters;
        }
    }

    internal void UpdateAt(Point pointer, Color? color)
    {
        Rectangle area = Screen.FromPoint(pointer).Bounds;
        int gap = Scale(20);
        int width = Scale(125);
        int height = Scale(36);
        int x = pointer.X + gap + width <= area.Right ? pointer.X + gap : pointer.X - gap - width;
        int y = pointer.Y + gap + height <= area.Bottom ? pointer.Y + gap : pointer.Y - gap - height;
        var bounds = new Rectangle(x, y, width, height);
        if (Bounds != bounds)
        {
            Bounds = bounds;
        }

        if (sample != color)
        {
            sample = color;
            Invalidate();
        }

        if (!Visible)
        {
            Show();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        ControlPaint.DrawBorder(e.Graphics, ClientRectangle, SystemColors.WindowText, ButtonBorderStyle.Solid);
        var swatch = new Rectangle(Scale(7), Scale(7), Scale(22), Scale(22));
        if (sample is Color color)
        {
            using var brush = new SolidBrush(color);
            e.Graphics.FillRectangle(brush, swatch);
        }

        ControlPaint.DrawBorder(e.Graphics, swatch, SystemColors.WindowText, ButtonBorderStyle.Solid);
        var label = new Rectangle(Scale(37), 0, ClientSize.Width - Scale(40), ClientSize.Height);
        TextRenderer.DrawText(e.Graphics, sample is Color rgb ? PixelSampler.Hex(rgb) : "—", Font, label,
            SystemColors.WindowText, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    private int Scale(int value) => (value * DeviceDpi + 48) / 96;
}
