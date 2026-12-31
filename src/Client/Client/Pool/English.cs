using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Pool;

/// <summary>
/// The spin control: a big cue ball with the mark where the cue's tip will strike it, within 3/5 of the radius from the centre. The
/// mouse and the fingers on it go to the <see cref="TableHands"/>.
/// </summary>
public class English : YahooControl
{
    /// <summary>The ball's radius.</summary>
    private const int Radius = 23;

    /// <summary>How far from the centre the mark may go.</summary>
    private const int Reach = Controls.Reach / 2;

    /// <summary>Where the ball is drawn.</summary>
    private const int BallX = 2;
    private const int BallY = 20;

    /// <summary>Half the size of a mark.</summary>
    private const int MarkHalf = 6;

    /// <summary>The reach circle's colour.</summary>
    private static readonly RgbColor CircleColor = new(97, 141, 38);

    private readonly TableHands _hands;
    private readonly PixelImage _ballImage;
    private readonly PixelImage _centerMark;
    private readonly PixelImage _aimMark;

    /// <summary>Painted at all.</summary>
    private bool _shown;
    private string _caption = "";

    public English(TableHands hands)
        : base(50, 100)
    {
        _hands = hands;
        _ballImage = YahooPoolImageList.LoadImages().EnglishBall;
        _centerMark = YahooPoolImageList.LoadImages().EnglishCenterMark;
        _aimMark = YahooPoolImageList.LoadImages().EnglishAimMark;
    }

    /// <summary>The mark, from the ball's corner, in pixels.</summary>
    public YPoint Tip { get; } = new(Radius, Radius);

    public override bool OnMouseDown(MouseEvent e) => _hands.OnSpinBall(e);

    public override bool OnMouseDrag(MouseEvent e) => _hands.OnSpinBall(e);

    public override bool OnMouseUp(MouseEvent e) => _hands.OnSpinBall(e);

    public override bool OnMouseTakenAway(MouseEvent e) => _hands.OnSpinBall(e);

    /// <summary>Shows the mark at <paramref name="mark"/>, in half pixels from the centre.</summary>
    public void ShowMark(Vec mark) => MoveTo(Radius + mark.X / 2F, Radius + mark.Y / 2F);

    /// <summary>Shows a strike's contact point: (<paramref name="x"/>, <paramref name="y"/>) from the middle of the ball struck, in pixels (not in the original).</summary>
    public void ShowOffset(float x, float y) => MoveTo(Radius + x * 2, Radius + y * 2);

    private void MoveTo(float x, float y)
    {
        if (x != Tip.X || y != Tip.Y)
        {
            Tip.SetCoordinates(x, y);
            Invalidate();
        }
    }

    public override void Paint(YahooGraphics g)
    {
        if (_shown)
        {
            base.Paint(g);
            g.DrawImage(_ballImage, BallX, BallY);
            g.DrawImage(_centerMark, BallX + Radius - MarkHalf, BallY + Radius - MarkHalf);
            g.SetColor(CircleColor);
            g.DrawOval(BallX + Radius - Reach, BallY + Radius - Reach, Reach * 2, Reach * 2);
            g.DrawImage(_aimMark, (int)Tip.X + BallX - MarkHalf, (int)Tip.Y + BallY - MarkHalf);
            // Its own font (see PowerBar.CaptionFont): the graphics carry whichever font was set last.
            g.SetColor(RgbColor.Black);
            g.SetFont(PowerBar.CaptionFont);
            g.DrawString(_caption, 5, 80);
        }
    }

    public void SetCaption(string caption) => _caption = caption;

    public void SetVisible(bool visible) => _shown = visible;
}
