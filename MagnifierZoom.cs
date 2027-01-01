namespace ColorPicker;

internal sealed class MagnifierZoom
{
    private const int WheelStep = 120;
    internal const int MaximumCircleLevel = 4;
    private int circleRemainder;
    private int pixelRemainder;
    private (int Circle, int Pixel) lastCopied = (-1, 0);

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

            int nextPixel = Step(PixelLevel, delta, 0, 4, ref pixelRemainder);
            bool pixelChanged = nextPixel != PixelLevel;
            PixelLevel = nextPixel;
            return pixelChanged;
        }

        int next = Step(Level, delta, -1, MaximumCircleLevel, ref circleRemainder);
        bool changed = next != Level;
        Level = next;
        if (Level < 0)
        {
            PixelLevel = 0;
            pixelRemainder = 0;
        }

        return changed;
    }

    private static int Step(int level, int delta, int minimum, int maximum, ref int remainder)
    {
        remainder += delta;
        int next = Math.Clamp(level + remainder / WheelStep, minimum, maximum);
        remainder %= WheelStep;
        if ((next == minimum && remainder < 0) || (next == maximum && remainder > 0))
        {
            remainder = 0;
        }

        return next;
    }

    internal void RememberCopiedLevels() => lastCopied = (Level, PixelLevel);

    internal void RestoreCopiedLevels() => SetLevels(lastCopied.Circle, lastCopied.Pixel);

    internal void ForgetCopiedLevels() => lastCopied = (-1, 0);

    internal void Reset() => SetLevels(-1, 0);

    private void SetLevels(int circle, int pixel)
    {
        Level = circle;
        PixelLevel = pixel;
        circleRemainder = 0;
        pixelRemainder = 0;
    }
}
