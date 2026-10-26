using System;
using System.Collections.Generic;
using YPool.Client.Awt;
using YPool.Client.Toolkit;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// Java <c>y.po.Aim</c>: the aimer's overlay: the guide lines (cue ball path, its deflection, the object ball's
/// path) and the ghost ball where the cue ball will touch, in one of the <c>Style…</c> looks.
/// </summary>
public class Aim : YahooComponent
{
    public const int StyleAuto = 0;
    public const int StyleOutline = 1;
    public const int StyleGreenOutline = 2;
    public const int StyleRedOutline = 3;
    public const int StyleGhostImage = 4;

    /// <summary>Today's date for <see cref="StyleAuto"/> (Java <c>new Date()</c>); a hook for tests.</summary>
    public static Func<DateTime> Now = () => DateTime.Now;

    /// <summary>Java <c>a_e</c>: the guide lines' colour.</summary>
    private readonly JColor _lineColor;

    /// <summary>Java <c>a_h</c>.</summary>
    private readonly JColor _green;

    /// <summary>Java <c>a_f</c>.</summary>
    private readonly JImage? _ghostImage;

    /// <summary>Java <c>a_g</c>: the ghost ball's diameter.</summary>
    private readonly int _ghostSize;

    private int _markerStyle;

    /// <summary>Java <c>table</c>.</summary>
    private readonly IPoolAreaHandler _table;

    /// <summary>Java <c>line</c>.</summary>
    private readonly List<YLine> _lines;

    /// <summary>Java <c>path</c>: the ghost ball positions.</summary>
    private readonly List<YPoint> _path;

    /// <summary>Java <c>Aim(int, int, int, PoolAreaHandler)</c> (the third argument is ignored).</summary>
    public Aim(int width, int height, int unused, IPoolAreaHandler table)
        : base(width, height)
    {
        _lines = [];
        _path = [];

        _lineColor = new JColor(99, 142, 38);
        _green = new JColor(0, 220, 0);

        _ghostImage = YahooPoolImageList.LoadImages().GhostBall;
        _ghostSize = 20;
        _markerStyle = StyleGhostImage;

        _table = table;
        SetTransparent(true);
        SetLocation(0, 0);
    }

    /// <summary>Java <c>add</c>: three lines and a ghost ball.</summary>
    public void Add(YLine line1, YLine line2, YLine line3, YPoint path)
    {
        _lines.Add(line1);
        _lines.Add(line2);
        _lines.Add(line3);
        _path.Add(path);
        SetLocation(0, 0);
    }

    public void Clear()
    {
        _lines.Clear();
        _path.Clear();
    }

    /// <summary>The lines (for tests).</summary>
    public IReadOnlyList<YLine> Lines => _lines;

    /// <summary>The ghost ball positions (for tests).</summary>
    public IReadOnlyList<YPoint> Path => _path;

    public int GetMarkerStyle() => _markerStyle;

    private int GetResolvedMarkerStyle()
    {
        if (_markerStyle != StyleAuto)
        {
            return _markerStyle;
        }

        var date = Now();
        var month = date.Month - 1;
        var day = date.Day;

        // The original jar swaps in special ghost art on these calendar dates.
        // This source tree only has the generic fantom marker asset, so Auto
        // falls back to that image on the original special days and otherwise
        // keeps the default outlined marker.
        if (month == 1 && day == 14 || month == 5 && day == 3 || month == 9 && day == 31 || month == 0 && day == 1)
        {
            return StyleGhostImage;
        }

        return StyleOutline;
    }

    private JColor GetMarkerColor(int style) => style switch
    {
        StyleRedOutline => JColor.Red,
        StyleGreenOutline => _green,
        _ => JColor.White,
    };

    public void SetMarkerStyle(int style)
    {
        _markerStyle = style;
        Invalidate();
    }

    public override void Paint(YahooGraphics g)
    {
        base.Paint(g);

        if (_table.CueActive())
        {
            for (var i = 0; i < _lines.Count; i++)
            {
                var line = _lines[i];
                g.SetColor(_lineColor);
                g.DrawLine(line.X1, line.Y1, line.X2, line.Y2);
            }

            for (var i = 0; i < _path.Count; i++)
            {
                var point = _path[i];
                var style = GetResolvedMarkerStyle();

                if (style == StyleGhostImage && _ghostImage is not null)
                {
                    g.DrawImage(_ghostImage, (int)point.X - _ghostSize / 2, (int)point.Y - _ghostSize / 2, _ghostSize, _ghostSize);
                }
                else
                {
                    g.SetColor(GetMarkerColor(style));
                    g.DrawOval((int)point.X - _ghostSize / 2, (int)point.Y - _ghostSize / 2, _ghostSize, _ghostSize);

                    if (style == StyleGreenOutline)
                    {
                        g.DrawOval((int)point.X - (_ghostSize - 2) / 2, (int)point.Y - (_ghostSize - 2) / 2, _ghostSize - 2, _ghostSize - 2);
                    }
                }
            }
        }
    }
}
