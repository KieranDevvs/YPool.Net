namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.YLine</c>: integer (pixel) line, normalised so that X1 &lt;= X2.</summary>
public sealed class YLine
{
    public int X1;
    public int Y1;
    public int X2;
    public int Y2;

    public YLine() => SetCoordinates(0, 0, 0, 0);

    public YLine(int x1, int y1, int x2, int y2) => SetCoordinates(x1, y1, x2, y2);

    public void SetCoordinates(int x1, int y1, int x2, int y2)
    {
        if (x1 <= x2)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
        }
        else
        {
            X1 = x2;
            Y1 = y2;
            X2 = x1;
            Y2 = y1;
        }
    }

    public void SetCoordinates(YPoint start, YPoint end) =>
        SetCoordinates((int)Java.JavaMath.Rint(start.X), (int)Java.JavaMath.Rint(start.Y), (int)Java.JavaMath.Rint(end.X), (int)Java.JavaMath.Rint(end.Y));

    public override string ToString() => $"({X1},{Y1}  {X2},{Y2})";
}
