using System;

namespace YPool.Client.Drawing;

/// <summary><c>java.awt.Polygon</c>.</summary>
public sealed class Polygon
{
    public Polygon()
    {
    }

    public Polygon(int[] xpoints, int[] ypoints, int npoints)
    {
        XPoints = (int[])xpoints.Clone();
        YPoints = (int[])ypoints.Clone();
        NPoints = npoints;
    }

    public int NPoints { get; set; }

    public int[] XPoints { get; private set; } = new int[4];

    public int[] YPoints { get; private set; } = new int[4];

    public void AddPoint(int x, int y)
    {
        if (NPoints >= XPoints.Length)
        {
            int[] largerXPoints = new int[NPoints * 2], largerYPoints = new int[NPoints * 2];
            Array.Copy(XPoints, largerXPoints, NPoints);
            Array.Copy(YPoints, largerYPoints, NPoints);
            XPoints = largerXPoints;
            YPoints = largerYPoints;
        }

        XPoints[NPoints] = x;
        YPoints[NPoints] = y;
        NPoints++;
    }

    /// <summary>Removes every point (keeps the arrays, for a polygon rebuilt on every paint).</summary>
    public void Reset() => NPoints = 0;

    public void Translate(int deltaX, int deltaY)
    {
        for (var i = 0; i < NPoints; i++)
        {
            XPoints[i] += deltaX;
            YPoints[i] += deltaY;
        }
    }
}
