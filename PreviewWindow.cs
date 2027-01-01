using System.Drawing.Drawing2D;

namespace ColorPicker;

internal sealed class PreviewWindow : IDisposable
{
    private static Color SurfaceColor => SystemInformation.HighContrast
        ? SystemColors.Window : Color.FromArgb(32, 33, 39);
    private static Color TextColor => SystemInformation.HighContrast
        ? SystemColors.WindowText : Color.FromArgb(246, 244, 250);

    private readonly OverlaySurface target = new(hideCursor: true);
    private readonly OverlaySurface label = new(hideCursor: false);
    private Color? sample;
    private Color?[,]? pixels;
    private MagnifierLayout lens;

    internal PreviewWindow()
    {
        target.Paint += DrawTarget;
        label.Paint += DrawLabel;
    }

    internal bool SupportsCenteredOverlay => target.CaptureExcluded;

    internal MagnifierLayout CalculateLens(MagnifierZoom zoom)
    {
        int baseDiameter = target.Scale(110) | 1;
        int baseCell = (baseDiameter + 5) / 11;
        return new MagnifierLayout(target.Scale(110 + zoom.Level * 18) | 1,
            baseCell + target.Scale(zoom.PixelLevel * 3));
    }

    internal bool HideUnexcludedSurfaces(Rectangle sampleArea)
    {
        bool hidden = target.HideIfOverlapping(sampleArea);
        return label.HideIfOverlapping(sampleArea) || hidden;
    }

    internal void UpdateAt(Point pointer, Color? color, Color?[,]? magnified, MagnifierLayout layout)
    {
        Rectangle screen = Screen.FromPoint(pointer).Bounds;
        bool labelChanged = sample != color;
        sample = color;
        pixels = magnified;
        lens = layout;

        int radius = 0;
        if (SupportsCenteredOverlay)
        {
            int diameter = pixels is null ? target.Scale(17) | 1 : lens.Diameter;
            radius = diameter / 2;
            Rectangle targetBounds = new(pointer.X - radius, pointer.Y - radius, diameter, diameter);
            Rectangle visible = Rectangle.Intersect(screen, targetBounds);
            visible.Offset(-targetBounds.X, -targetBounds.Y);
            target.Place(targetBounds, visible, pixels is null ? SurfaceShape.Cross : SurfaceShape.Circle);
            target.Invalidate();
        }
        else
        {
            HideTarget();
        }

        int gap = label.Scale(12) + radius;
        Size labelSize = new(label.Scale(108), label.Scale(32));
        Rectangle labelBounds = PlaceLabel(pointer, gap, labelSize, screen);
        label.Place(labelBounds, new Rectangle(Point.Empty, labelSize), SurfaceShape.Label);
        if (labelChanged)
        {
            label.Invalidate();
        }
    }

    internal static Rectangle PlaceLabel(Point pointer, int gap, Size size, Rectangle screen)
    {
        int left = pointer.X + gap;
        int top = Math.Clamp(pointer.Y - size.Height / 2, screen.Top, Math.Max(screen.Top, screen.Bottom - size.Height));
        if (left + size.Width <= screen.Right)
        {
            return new Rectangle(new Point(left, top), size);
        }

        left = pointer.X - gap - size.Width;
        if (left >= screen.Left)
        {
            return new Rectangle(new Point(left, top), size);
        }

        left = Math.Clamp(pointer.X - size.Width / 2, screen.Left, Math.Max(screen.Left, screen.Right - size.Width));
        top = pointer.Y + gap + size.Height <= screen.Bottom
            ? pointer.Y + gap : Math.Max(screen.Top, pointer.Y - gap - size.Height);
        return new Rectangle(new Point(left, top), size);
    }

    internal void Hide()
    {
        HideTarget();
        label.Hide();
        pixels = null;
    }

    private void HideTarget()
    {
        bool hadTarget = target.Visible;
        target.Hide();
        if (hadTarget)
        {
            NativeMethods.SetCursor(Cursors.Default.Handle);
        }
    }

    private void DrawTarget(object? sender, PaintEventArgs e)
    {
        Graphics graphics = e.Graphics;
        int size = target.ClientSize.Width;
        int middle = size / 2;
        if (pixels is not { } grid)
        {
            using var outline = new Pen(SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(24, 24, 27),
                target.Scale(3));
            graphics.DrawLine(outline, 0, middle, size - 1, middle);
            graphics.DrawLine(outline, middle, 0, middle, size - 1);
            graphics.DrawLine(Pens.White, 0, middle, size - 1, middle);
            graphics.DrawLine(Pens.White, middle, 0, middle, size - 1);
            return;
        }

        graphics.Clear(SurfaceColor);
        int count = grid.GetLength(0);
        using var brush = new SolidBrush(Color.Black);
        for (int y = 0; y < count; y++)
        {
            for (int x = 0; x < count; x++)
            {
                if (grid[x, y] is Color pixel)
                {
                    brush.Color = pixel;
                    graphics.FillRectangle(brush, lens.CellBounds(x, y));
                }
            }
        }

        Rectangle center = lens.CellBounds(count / 2, count / 2);
        graphics.DrawRectangle(Pens.Black, center.X - 1, center.Y - 1, center.Width + 1, center.Height + 1);
        graphics.DrawRectangle(Pens.White, center.X, center.Y, center.Width - 1, center.Height - 1);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.DrawEllipse(Pens.White, 1, 1, size - 3, size - 3);
    }

    private void DrawLabel(object? sender, PaintEventArgs e)
    {
        Graphics graphics = e.Graphics;
        graphics.Clear(SurfaceColor);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var edge = Rectangle.Inflate(label.ClientRectangle, -1, -1);
        using var border = new Pen(SystemInformation.HighContrast ? TextColor : Color.FromArgb(79, 78, 92));
        using var outline = RoundedPath(edge, label.Scale(6));
        graphics.DrawPath(border, outline);
        int swatchSize = label.Scale(16);
        var swatch = new Rectangle(label.Scale(9), (label.ClientSize.Height - swatchSize) / 2, swatchSize, swatchSize);
        if (sample is Color color)
        {
            using var fill = new SolidBrush(color);
            using var swatchShape = RoundedPath(swatch, label.Scale(3));
            graphics.FillPath(fill, swatchShape);
        }

        var textArea = Rectangle.FromLTRB(swatch.Right + label.Scale(7), 0, label.ClientSize.Width - label.Scale(5), label.ClientSize.Height);
        TextRenderer.DrawText(graphics, sample is Color rgb ? PixelSampler.Hex(rgb) : "—", label.Font,
            textArea, TextColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    private static GraphicsPath RoundedPath(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        int diameter = radius * 2;
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        Hide();
        target.Dispose();
        label.Dispose();
    }

    private enum SurfaceShape { Cross, Circle, Label }

    private sealed class OverlaySurface : Form
    {
        private readonly bool hideCursor;
        private bool captureExcluded;
        private (SurfaceShape Shape, Size Size, Rectangle Clip, int Dpi)? shapeKey;

        internal OverlaySurface(bool hideCursor)
        {
            this.hideCursor = hideCursor;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = SurfaceColor;
        }

        internal bool CaptureExcluded
        {
            get
            {
                _ = Handle;
                return captureExcluded;
            }
        }

        internal int Scale(int value) => (value * DeviceDpi + 48) / 96;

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

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            captureExcluded = NativeMethods.SetWindowDisplayAffinity(Handle, NativeMethods.ExcludeFromCapture);
        }

        protected override void WndProc(ref Message message)
        {
            const int setCursor = 0x0020;
            if (hideCursor && message.Msg == setCursor)
            {
                NativeMethods.SetCursor(0);
                message.Result = 1;
                return;
            }

            base.WndProc(ref message);
        }

        internal bool HideIfOverlapping(Rectangle area)
        {
            if (!Visible || captureExcluded || !Bounds.IntersectsWith(area))
            {
                return false;
            }

            Hide();
            return true;
        }

        internal void Place(Rectangle bounds, Rectangle clip, SurfaceShape shape)
        {
            if (Bounds != bounds)
            {
                Bounds = bounds;
            }

            Size size = bounds.Size;
            var key = (shape, size, clip, DeviceDpi);
            if (shapeKey != key)
            {
                var local = new Rectangle(Point.Empty, size);
                using var path = shape == SurfaceShape.Label ? RoundedPath(local, Scale(7)) : new GraphicsPath();
                if (shape == SurfaceShape.Circle)
                {
                    path.AddEllipse(local);
                }
                else if (shape == SurfaceShape.Cross)
                {
                    int half = Scale(2);
                    int thickness = half * 2 + 1;
                    path.AddRectangle(new Rectangle(0, size.Height / 2 - half, size.Width, thickness));
                    path.AddRectangle(new Rectangle(size.Width / 2 - half, 0, thickness, size.Height));
                    path.FillMode = FillMode.Winding;
                }

                var region = new Region(path);
                region.Intersect(clip);
                Region = region;
                shapeKey = key;
                Invalidate();
            }

            if (!Visible)
            {
                Show();
            }
        }
    }
}
