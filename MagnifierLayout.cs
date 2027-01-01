namespace ColorPicker;

internal readonly record struct MagnifierLayout(int Diameter, int CellSize)
{
    internal int SampleSize => 2 * ((Diameter / 2 + CellSize / 2) / CellSize) + 1;

    internal Rectangle CellBounds(int x, int y)
    {
        int first = Diameter / 2 - CellSize / 2 - SampleSize / 2 * CellSize;
        return new Rectangle(first + x * CellSize, first + y * CellSize, CellSize, CellSize);
    }
}
