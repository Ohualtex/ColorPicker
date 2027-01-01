namespace ColorPicker;

internal sealed class MagnifierZoom
{
    private const int WheelStep = 120;
    private int circleRemainder;
    private int pixelRemainder;

    internal int Level { get; private set; } = -1;
    internal int PixelLevel { get; private set; }

    internal bool Scroll(int delta, bool resizePixel)
    {
        if (resizePixel)
        {
            if (Level < 0)
            {
                return false;
            }

            int nextPixel = Step(PixelLevel, delta, 0, ref pixelRemainder);
            bool pixelChanged = nextPixel != PixelLevel;
            PixelLevel = nextPixel;
            return pixelChanged;
        }

        int next = Step(Level, delta, -1, ref circleRemainder);
        bool changed = next != Level;
        Level = next;
        if (Level < 0)
        {
            PixelLevel = 0;
            pixelRemainder = 0;
        }

        return changed;
    }

    private static int Step(int level, int delta, int minimum, ref int remainder)
    {
        const int maximum = 4;
        remainder += delta;
        int next = Math.Clamp(level + remainder / WheelStep, minimum, maximum);
        remainder %= WheelStep;
        if ((next == minimum && remainder < 0) || (next == maximum && remainder > 0))
        {
            remainder = 0;
        }

        return next;
    }

    internal void Reset()
    {
        Level = -1;
        PixelLevel = 0;
        circleRemainder = 0;
        pixelRemainder = 0;
    }
}
