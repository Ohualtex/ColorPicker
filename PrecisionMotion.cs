namespace ColorPicker;

internal struct PrecisionMotion
{
    private const int Divisor = 4;
    private int remainingX;
    private int remainingY;

    internal Point Move(Point current, Point proposed)
    {
        int x = proposed.X - current.X + remainingX;
        int y = proposed.Y - current.Y + remainingY;
        remainingX = x % Divisor;
        remainingY = y % Divisor;
        return new Point(current.X + x / Divisor, current.Y + y / Divisor);
    }
}
