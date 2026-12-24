namespace ColorPicker;

internal sealed class MagnifierZoom
{
    private const int WheelStep = 120;
    private static readonly int[] SampleSizes = [11, 9, 7, 5, 3];
    private int remainder;

    internal int Level { get; private set; } = -1;
    internal int SampleSize => Level < 0 ? 1 : SampleSizes[Level];

    internal bool Scroll(int delta)
    {
        remainder += delta;
        int steps = remainder / WheelStep;
        remainder %= WheelStep;

        int next = Math.Clamp(Level + steps, -1, SampleSizes.Length - 1);
        if ((next < 0 && remainder < 0) || (next == SampleSizes.Length - 1 && remainder > 0))
        {
            remainder = 0;
        }

        bool changed = next != Level;
        Level = next;
        return changed;
    }

    internal void Reset()
    {
        Level = -1;
        remainder = 0;
    }
}
