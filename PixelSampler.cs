namespace ColorPicker;

internal static class PixelSampler
{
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
