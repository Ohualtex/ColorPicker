namespace ColorPicker;

internal sealed class PreviewWindow : Form
{
    private Color? sample;
    private Color?[,]? magnifierPixels;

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

    internal void UpdateAt(Point pointer, Color? color, Color?[,]? pixels)
    {
        Rectangle area = Screen.FromPoint(pointer).Bounds;
        int gap = Scale(20);
        int width = Scale(125);
        int height = Scale(36) + (pixels is null ? 0 : GridSize + Scale(7));
        int x = pointer.X + gap + width <= area.Right ? pointer.X + gap : pointer.X - gap - width;
        int y = pointer.Y + gap + height <= area.Bottom ? pointer.Y + gap : pointer.Y - gap - height;
        var bounds = new Rectangle(x, y, width, height);
        if (Bounds != bounds)
        {
            Bounds = bounds;
        }

        if (sample != color || magnifierPixels != pixels)
        {
            sample = color;
            magnifierPixels = pixels;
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
        var label = new Rectangle(Scale(37), 0, ClientSize.Width - Scale(40), Scale(36));
        TextRenderer.DrawText(e.Graphics, sample is Color rgb ? PixelSampler.Hex(rgb) : "—", Font, label,
            SystemColors.WindowText, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

        if (magnifierPixels is { } pixels)
        {
            DrawMagnifier(e.Graphics, pixels);
        }
    }

    private void DrawMagnifier(Graphics graphics, Color?[,] pixels)
    {
        int cellSize = Scale(14);
        int left = (ClientSize.Width - GridSize) / 2;
        int top = Scale(36);
        graphics.FillRectangle(SystemBrushes.ControlDark, left, top, GridSize, GridSize);

        using var brush = new SolidBrush(Color.Black);
        for (int y = 0; y < PixelSampler.MagnifierSize; y++)
        {
            for (int x = 0; x < PixelSampler.MagnifierSize; x++)
            {
                if (pixels[x, y] is Color pixel)
                {
                    brush.Color = pixel;
                    graphics.FillRectangle(brush, left + x * cellSize, top + y * cellSize, cellSize, cellSize);
                }
            }
        }

        int centerOffset = PixelSampler.MagnifierRadius * cellSize;
        var center = new Rectangle(left + centerOffset, top + centerOffset, cellSize - 1, cellSize - 1);
        graphics.DrawRectangle(Pens.Black, center);
        center.Inflate(-1, -1);
        graphics.DrawRectangle(Pens.White, center);
    }

    private int GridSize => PixelSampler.MagnifierSize * Scale(14);

    private int Scale(int value) => (value * DeviceDpi + 48) / 96;
}
