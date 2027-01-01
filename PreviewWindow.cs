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
    private string? sampleText;
    private CopyFormat previousFormat;
    private Color?[,]? pixels;
    private MagnifierLayout lens;
    private Rectangle targetShape;

    internal PreviewWindow()
    {
        target.Paint += DrawTarget;
        label.Paint += DrawLabel;
    }

    internal bool SupportsCenteredOverlay => target.CaptureExcluded;

    internal MagnifierLayout CalculateLens(MagnifierZoom zoom)
    {
        int baseDiameter = CircleDiameter(0);
        int baseCell = (baseDiameter + 5) / 11;
        return new MagnifierLayout(CircleDiameter(zoom.Level),
            baseCell + target.Scale(zoom.PixelLevel * 3));
    }

    private int CircleDiameter(int level) => target.Scale(110 + level * 18) | 1;

    private static Rectangle CenteredSquare(Point center, int diameter) =>
        new(center.X - diameter / 2, center.Y - diameter / 2, diameter, diameter);

    internal bool HideUnexcludedSurfaces(Rectangle sampleArea)
    {
        bool hidden = target.HideIfOverlapping(sampleArea);
        return label.HideIfOverlapping(sampleArea) || hidden;
    }

    internal void UpdateAt(Point pointer, Color? color, Color?[,]? magnified, MagnifierLayout layout,
        CopyFormat format = CopyFormat.Hex)
    {
        Rectangle screen = Screen.FromPoint(pointer).Bounds;
        bool labelChanged = sample != color || previousFormat != format;
        if (labelChanged)
        {
            sampleText = color is Color rgb ? new ColorFormats(PixelSampler.Hex(rgb)).Format(format) : null;
            previousFormat = format;
        }
        bool targetChanged = lens != layout || !SamePixels(pixels, magnified);
        sample = color;
        pixels = magnified;
        lens = layout;

        int radius = 0;
        if (SupportsCenteredOverlay)
        {
            int diameter = pixels is null ? target.Scale(17) | 1 : lens.Diameter;
            radius = diameter / 2;
            // Keep the native origin and size stable throughout the wheel steps.
            int canvas = CircleDiameter(MagnifierZoom.MaximumCircleLevel);
            Rectangle targetBounds = CenteredSquare(pointer, canvas);
            targetShape = CenteredSquare(new Point(canvas / 2, canvas / 2), diameter);
            Rectangle visible = Rectangle.Intersect(screen, targetBounds);
            visible.Offset(-targetBounds.X, -targetBounds.Y);
            bool geometryChanged = target.Place(targetBounds, targetShape, visible,
                pixels is null ? SurfaceShape.Cross : SurfaceShape.Circle);
            if (geometryChanged || targetChanged)
            {
                target.Invalidate();
                if (geometryChanged)
                {
                    target.Update();
                }
            }
        }
        else
        {
            HideTarget();
        }

        int gap = label.Scale(12) + radius;
        int labelWidth = format switch { CopyFormat.Rgb => 180, CopyFormat.Hsl => 236, _ => 108 };
        Size labelSize = new(label.Scale(labelWidth), label.Scale(32));
        Rectangle labelBounds = PlaceLabel(pointer, gap, labelSize, screen);
        var labelShape = new Rectangle(Point.Empty, labelSize);
        label.Place(labelBounds, labelShape, labelShape, SurfaceShape.Label);
        if (labelChanged)
        {
            label.Invalidate();
        }
    }

    private static bool SamePixels(Color?[,]? previous, Color?[,]? current)
    {
        if (previous is null || current is null)
        {
            return previous == current;
        }

        int size = current.GetLength(0);
        if (previous.GetLength(0) != size)
        {
            return false;
        }

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (previous[x, y] != current[x, y])
                {
                    return false;
                }
            }
        }

        return true;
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
        int size = targetShape.Width;
        int middle = size / 2;
        graphics.TranslateTransform(targetShape.X, targetShape.Y);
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

        using var brush = new SolidBrush(SurfaceColor);
        graphics.FillRectangle(brush, 0, 0, size, size);
        int count = grid.GetLength(0);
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
        TextRenderer.DrawText(graphics, sampleText ?? "—", label.Font,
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
        private (SurfaceShape Shape, Rectangle Local, Rectangle Clip, int Dpi)? shapeKey;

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

        internal bool Place(Rectangle bounds, Rectangle local, Rectangle clip, SurfaceShape shape)
        {
            if (Bounds != bounds)
            {
                if (!hideCursor || Size == bounds.Size ||
                    !NativeMethods.SetWindowPos(Handle, 0, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                        NativeMethods.WindowResizeWithoutRedraw))
                {
                    Bounds = bounds;
                }
            }

            var key = (shape, local, clip, DeviceDpi);
            bool shapeChanged = shapeKey != key;
            if (shapeChanged)
            {
                using var path = shape == SurfaceShape.Label ? RoundedPath(local, Scale(7)) : new GraphicsPath();
                if (shape == SurfaceShape.Circle)
                {
                    path.AddEllipse(local);
                }
                else if (shape == SurfaceShape.Cross)
                {
                    int half = Scale(2);
                    int thickness = half * 2 + 1;
                    path.AddRectangle(new Rectangle(local.Left, local.Top + local.Height / 2 - half, local.Width, thickness));
                    path.AddRectangle(new Rectangle(local.Left + local.Width / 2 - half, local.Top, thickness, local.Height));
                    path.FillMode = FillMode.Winding;
                }

                using var region = new Region(path);
                region.Intersect(clip);
                ApplyRegion(region);
                shapeKey = key;
                if (!hideCursor)
                {
                    Invalidate();
                }
            }

            bool opening = !Visible;
            if (opening)
            {
                Show();
            }

            return shapeChanged || opening;
        }

        private void ApplyRegion(Region region)
        {
            if (hideCursor)
            {
                using Graphics graphics = CreateGraphics();
                nint nativeRegion = region.GetHrgn(graphics);
                if (NativeMethods.SetWindowRgn(Handle, nativeRegion, redraw: false) != 0)
                {
                    // The window owns the region after a successful call.
                    return;
                }

                NativeMethods.DeleteObject(nativeRegion);
            }

            Region = region.Clone();
        }
    }
}
