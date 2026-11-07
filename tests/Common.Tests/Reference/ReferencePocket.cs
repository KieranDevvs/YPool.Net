namespace YPool.Common.Tests.Reference;

/// <summary>A pocket: its centre and radius (pixels).</summary>
public readonly record struct ReferencePocket(double X, double Y, double Radius)
{
    /// <summary>How much further than its radius a pocket pulls a ball (<c>Pocket.Margin</c>, 2/65536).</summary>
    public const double Margin = 2.0 / 65536;

    /// <summary>The pull's strength (<c>Pocket.Pull</c>, 6/65536 of a pixel a tick).</summary>
    public const double Pull = 6.0 / 65536;

    /// <summary>
    /// How much nearer than its radius a ball's centre must be to drop (<c>Fixed.Epsilon</c>): the model's threshold,
    /// kept as the same number.
    /// </summary>
    public const double Inside = 1.0 / 65536;

    public double Distance(double x, double y)
    {
        var deltaX = x - X;
        var deltaY = y - Y;

        return System.Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }

    /// <summary>A ball whose centre is at (x, y) drops in (<c>Pocket.Captures</c>).</summary>
    public bool Captures(double x, double y) => Distance(x, y) < Radius - Inside;
}
