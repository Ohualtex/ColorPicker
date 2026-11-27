using System.ComponentModel;

namespace ColorPicker;

internal static class PixelSampler
{
    internal const int MagnifierSize = 7;
    internal const int MagnifierRadius = MagnifierSize / 2;

    internal static Rectangle MagnifierBounds(Point center) =>
        new(center.X - MagnifierRadius, center.Y - MagnifierRadius, MagnifierSize, MagnifierSize);

    internal static Color?[,]? ReadArea(Rectangle area, Point center)
    {
        Rectangle screen = Screen.FromPoint(center).Bounds;
        if (!screen.Contains(center))
        {
            return null;
        }

        Rectangle visible = Rectangle.Intersect(area, screen);
        try
        {
            using var bitmap = new Bitmap(visible.Width, visible.Height);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.CopyFromScreen(visible.Location, Point.Empty, visible.Size);
            }

            var pixels = new Color?[area.Width, area.Height];
            int offsetX = visible.X - area.X;
            int offsetY = visible.Y - area.Y;
            for (int y = 0; y < visible.Height; y++)
            {
                for (int x = 0; x < visible.Width; x++)
                {
                    pixels[offsetX + x, offsetY + y] = bitmap.GetPixel(x, y);
                }
            }

            return pixels;
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    internal static Color? Read(Point point)
    {
        if (!SystemInformation.VirtualScreen.Contains(point))
        {
            return null;
        }

        nint dc = NativeMethods.GetDC(0);
        if (dc == 0)
        {
            return null;
        }

        try
        {
            uint value = NativeMethods.GetPixel(dc, point.X, point.Y);
            return value == NativeMethods.InvalidPixel
                ? null
                : Color.FromArgb((int)(value & 0xFF), (int)((value >> 8) & 0xFF), (int)((value >> 16) & 0xFF));
        }
        finally
        {
            NativeMethods.ReleaseDC(0, dc);
        }
    }

    internal static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
