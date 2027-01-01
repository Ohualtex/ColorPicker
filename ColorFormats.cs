using System.Globalization;

namespace ColorPicker;

internal readonly record struct ColorFormats
{
    internal ColorFormats(string hex)
    {
        int packed = int.Parse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        Hex = hex;
        Red = (byte)(packed >> 16);
        Green = (byte)(packed >> 8);
        Blue = (byte)packed;
    }

    internal string Hex { get; }
    internal byte Red { get; }
    internal byte Green { get; }
    internal byte Blue { get; }

    internal string Rgb => FormattableString.Invariant($"rgb({Red}, {Green}, {Blue})");

    internal string Format(CopyFormat format) => format switch
    {
        CopyFormat.Rgb => Rgb,
        CopyFormat.Hsl => Hsl,
        _ => Hex,
    };

    internal string Hsl
    {
        get
        {
            double red = Red / 255d;
            double green = Green / 255d;
            double blue = Blue / 255d;
            double maximum = Math.Max(red, Math.Max(green, blue));
            double minimum = Math.Min(red, Math.Min(green, blue));
            double range = maximum - minimum;
            double lightness = (maximum + minimum) / 2;
            if (range == 0)
            {
                return FormattableString.Invariant($"hsl(0, 0%, {lightness * 100:0.#}%)");
            }

            double saturation = range / (1 - Math.Abs(2 * lightness - 1));
            double hue = maximum == red ? (green - blue) / range
                : maximum == green ? (blue - red) / range + 2
                : (red - green) / range + 4;
            hue = Math.Round((hue * 60 + 360) % 360, 1, MidpointRounding.AwayFromZero) % 360;
            return FormattableString.Invariant($"hsl({hue:0.#}, {saturation * 100:0.#}%, {lightness * 100:0.#}%)");
        }
    }
}
