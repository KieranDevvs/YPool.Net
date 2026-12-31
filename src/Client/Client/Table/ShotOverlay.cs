using System;
using YPool.Client.Core.Room;
using YPool.Client.Drawing;
using YPool.Client.Pool;
using YPool.Client.Toolkit;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Client.Table;

/// <summary>
/// Drawn over the recorder's table before a shot: the cue as it was aimed (from the tip, away from the ball), the
/// line the ball was sent along, and the cue tip.
/// </summary>
public sealed class ShotOverlay : YahooComponent
{
    private static readonly RgbColor CueColor = new(0xf0e0b0);
    private static readonly RgbColor AimColor = new(0xffffff);
    private float _tipX;
    private float _tipY;
    private float _ballX;
    private float _ballY;
    private bool _visible;
    private int _originX;
    private int _originY;

    public ShotOverlay()
        : base(1, 1)
    {
        SetTransparent(true);
    }

    /// <summary>Shows <paramref name="capture"/>'s cue on <paramref name="area"/> (null: hides it).</summary>
    public void Show(ShotCapture? capture, ShownGame game, PoolArea area)
    {
        _visible = capture is not null;

        if (capture is not null)
        {
            var ball = game.Balls[capture.Strike.Index];
            _ballX = ball.FloatX;
            _ballY = ball.FloatY;
            _tipX = _ballX + Fixed.FromRaw(capture.Strike.Tip.X).ToFloat();
            _tipY = _ballY + Fixed.FromRaw(capture.Strike.Tip.Y).ToFloat();
        }

        // Table pixels are the aimer's coordinates: place the overlay over the aimer.
        var aimer = area.PoolAimer;
        YahooComponent? parent = Parent;
        _originX = aimer.GetWorldLeft(parent) ;
        _originY = aimer.GetWorldTop(parent);
        SetBounds(_originX, _originY, Math.Max(aimer.Width, 1), Math.Max(aimer.Height, 1));
        Invalidate();
    }

    public override void Paint(YahooGraphics table)
    {
        if (!_visible)
        {
            return;
        }

        // Clipped to the table, so long cue and aim lines don't run over the buttons below it.
        var graphics = table.Create(0, 0, Width, Height);
        var deltaX = _tipX - _ballX;
        var deltaY = _tipY - _ballY;
        var length = MathF.Sqrt(deltaX * deltaX + deltaY * deltaY);

        if (length < 0.001F)
        {
            return;
        }

        var directionX = deltaX / length;
        var directionY = deltaY / length;
        // The cue: from the tip, 180 px back.
        graphics.SetColor(CueColor);
        graphics.DrawLine((int)MathF.Round(_tipX), (int)MathF.Round(_tipY), (int)MathF.Round(_tipX + directionX * 180), (int)MathF.Round(_tipY + directionY * 180));
        graphics.DrawLine((int)MathF.Round(_tipX + directionY), (int)MathF.Round(_tipY - directionX), (int)MathF.Round(_tipX + directionX * 180 + directionY), (int)MathF.Round(_tipY + directionY * 180 - directionX));
        // The aim: from the ball's centre, 120 px on.
        graphics.SetColor(AimColor);
        graphics.DrawLine((int)MathF.Round(_ballX), (int)MathF.Round(_ballY), (int)MathF.Round(_ballX - directionX * 120), (int)MathF.Round(_ballY - directionY * 120));
        graphics.DrawOval((int)MathF.Round(_tipX) - 2, (int)MathF.Round(_tipY) - 2, 4, 4);
    }
}
