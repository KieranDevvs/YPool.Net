using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary><c>y.utils.Arrow</c>: the block-arrow polygon used for turn indicators and the aiming arrow.</summary>
public static class Arrow
{
    /// <summary>
    /// Java <c>Jy</c>: an arrow <paramref name="width"/>×<paramref name="height"/> (before rotation) at (x, y),
    /// pointing up (direction 0), right (1, and any other value), down (2) or left (3). The head is half the
    /// height; the shaft is two thirds of the width.
    /// </summary>
    public static Polygon Create(int x, int y, int width, int height, int direction)
    {
        var inset = width / 6;
        var half = height / 2;

        var arrow = new Polygon();
        arrow.AddPoint(width / 2, 0);
        arrow.AddPoint(width - 1, half - 1);
        arrow.AddPoint(width - inset - 1, half - 1);
        arrow.AddPoint(width - inset - 1, height - 1);
        arrow.AddPoint(inset, height - 1);
        arrow.AddPoint(inset, half - 1);
        arrow.AddPoint(0, half - 1);
        arrow.AddPoint(width / 2, 0);

        var result = new Polygon();

        for (var i = 0; i < arrow.NPoints; i++)
        {
            switch (direction)
            {
                case 0:
                    result.AddPoint(x + arrow.XPoints[i], y + arrow.YPoints[i]);
                    break;
                case 2:
                    result.AddPoint(x + arrow.XPoints[i], y + height - arrow.YPoints[i] - 1);
                    break;
                case 3:
                    result.AddPoint(x + arrow.YPoints[i], y + width - arrow.XPoints[i] - 1);
                    break;
                default:
                    result.AddPoint(x + height - arrow.YPoints[i] - 1, y + arrow.XPoints[i]);
                    break;
            }
        }

        return result;
    }
}
