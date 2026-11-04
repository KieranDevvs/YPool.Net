using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// Java <c>y.po.SelectTypeDialog</c>: after an open-table pot, the shooter picks solids or stripes (shown at once).
/// </summary>
public class SelectTypeDialog : YahooDialog
{
    /// <summary>Java <c>table</c>.</summary>
    private ISelectTypeDialogOwner? _table;

    /// <summary>Java <c>std_b</c>: the question.</summary>
    private readonly YahooLabel _question;

    /// <summary>Java <c>e</c> / <c>std_f</c>: the icons' cells.</summary>
    private readonly YahooControl _solidsCell;
    private readonly YahooControl _stripesCell;

    /// <summary>Java <c>std_g</c> / <c>h</c>: the stripes and solids icons.</summary>
    private readonly YahooImage _stripesImage;
    private readonly YahooImage _solidsImage;

    /// <summary>Java <c>i</c>: stripes.</summary>
    private readonly YahooButton _stripesButton;

    /// <summary>Java <c>j</c>: solids.</summary>
    private readonly YahooButton _solidsButton;

    /// <summary>Java <c>k</c> (created, never shown).</summary>
    private readonly YahooButton _unusedButton;

    public SelectTypeDialog(ISelectTypeDialogOwner table, YahooControl owner)
        : base(owner, table.GetApplet().LookupString(0x665011bf))
    {
        _table = table;

        var image = YahooPoolImageList.LoadImages().SolidsIcon;
        var image1 = YahooPoolImageList.LoadImages().StripesIcon;
        _solidsImage = new YahooImage(null, 20, 20);
        _solidsImage.SetImage(image);
        _stripesImage = new YahooImage(null, 20, 20);
        _stripesImage.SetImage(image1);

        _solidsButton = new YahooButton(_table.GetApplet().LookupString(0x665011c1));
        _stripesButton = new YahooButton(_table.GetApplet().LookupString(0x665011c2));
        _unusedButton = new YahooButton(_table.GetApplet().LookupString(0x665011c0));

        _solidsCell = new YahooControl(1);
        _stripesCell = new YahooControl(1);
        _solidsCell.SetBackColor(new RgbColor(45, 109, 43));
        _stripesCell.SetBackColor(new RgbColor(45, 109, 43));
        _solidsCell.Add(_solidsImage, 10, 0, 0, 1, 1, 0, 0);
        _stripesCell.Add(_stripesImage, 10, 0, 0, 1, 1, 1, 0);

        _question = new YahooLabel(_table.GetApplet().LookupString(0x6650125c));
        Add(_question, 10, 2, 2, 2, 1, 0, 0);
        Add(_solidsCell, 10, 2, 2, 1, 1, 0, 1);
        Add(_stripesCell, 10, 2, 2, 1, 1, 1, 1);
        Add(_solidsButton, 10, 2, 2, 1, 1, 0, 2);
        Add(_stripesButton, 10, 2, 2, 1, 1, 1, 2);

        Show();
    }

    /// <summary>The solids and stripes buttons (for tests).</summary>
    public YahooButton SolidsButton => _solidsButton;

    public YahooButton StripesButton => _stripesButton;

    /// <summary>Java <c>k</c>.</summary>
    public YahooButton UnusedButton => _unusedButton;

    public override void Close()
    {
        _table = null;
        base.Close();
    }

    public override bool OnActionEvent(ActionEvent e)
    {
        if (e.Target == _solidsButton)
        {
            _table!.SelectMyGroup(BallGroup.Solids);
            Close();

            return true;
        }

        if (e.Target == _stripesButton)
        {
            _table!.SelectMyGroup(BallGroup.Stripes);
            Close();

            return true;
        }

        return false;
    }
}
