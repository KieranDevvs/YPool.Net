using System.Globalization;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Room;

/// <summary>
/// The "Game Options" dialog of a new pool table: the game (8-Ball, 9-Ball,
/// or practice), Rated game, Shot timer (with its seconds), Allow Force Forfeit, a description, Start / Cancel.
/// The rated / timer / forfeit options are only shown for a game; the seconds box only with the timer ticked.
/// </summary>
internal sealed class PoolTableCreatorDialog : YahooDialog
{
    private readonly RoomApplet _applet;

    /// <summary>Two cards: nothing (practice) / the game options.</summary>
    private readonly YahooControl _gameOptionsCards;

    /// <summary>The game options (rated, timer, force forfeit).</summary>
    private readonly YahooControl _gameOptions;

    /// <summary>Two cards: the "Shot timer" caption / the seconds box.</summary>
    private readonly YahooControl _timerCards;

    private readonly TableDescription _description;

    public PoolTableCreatorDialog(RoomApplet applet, YahooControl owner)
        : base(owner, applet.LookupString(TextId.CreateTableTitle))
    {
        TimerTextBox = new YahooNumericTextBox(applet.TimerHandler, "30", 20);
        StartButton = new YahooButton(applet.LookupString(TextId.CreateTableStart));
        CancelButton = new YahooButton(applet.LookupString(TextId.CreateTableCancel));
        _applet = applet;

        var category = applet.GetParameter("category");
        var competitive = category is not null && category != "social";

        TrainingCheckBox = new YahooCheckBox("8-Ball Training", null, competitive);
        Add(TrainingCheckBox, 17, 0, 0, 2, 1, 0, 0);
        TrainingCheckBox.SetChecked(false);
        NineBallTrainingCheckBox = new YahooCheckBox("9-Ball Training", TrainingCheckBox, competitive);
        Add(NineBallTrainingCheckBox, 17, 0, 0, 2, 1, 0, 1);
        NineBallTrainingCheckBox.SetChecked(false);
        EightBallGameCheckBox = new YahooCheckBox("8-Ball", TrainingCheckBox, competitive);
        Add(EightBallGameCheckBox, 17, 0, 0, 2, 1, 0, 2);
        EightBallGameCheckBox.SetChecked(true);
        NineBallGameCheckBox = new YahooCheckBox("9-Ball", TrainingCheckBox, competitive);
        Add(NineBallGameCheckBox, 17, 0, 0, 2, 1, 0, 3);
        NineBallGameCheckBox.SetChecked(false);

        _gameOptionsCards = new YahooControl(2);
        _gameOptions = new YahooControl(0);
        RatedCheckBox = new YahooCheckBox(applet.LookupString(TextId.RatedGame), null, competitive);
        _gameOptions.Add(RatedCheckBox, 17, 0, 0, 2, 1, 0, 0);
        RatedCheckBox.SetChecked(true);
        TimerCheckBox = new YahooCheckBox("");
        _gameOptions.Add(TimerCheckBox, 17, 0, 0, 1, 1, 0, 1);
        ForceForfeitCheckBox = new YahooCheckBox("Allow Force Forfeit");
        ForceForfeitCheckBox.SetChecked(true);
        _gameOptions.Add(ForceForfeitCheckBox, 17, 0, 0, 2, 1, 0, 2);

        _timerCards = new YahooControl(2);
        var seconds = new YahooControl(0);
        seconds.Add(new YahooLabel(applet.LookupString(TextId.TimePerMove)), 17, 0, 0, 1, 1, 0, 0);
        seconds.Add(TimerTextBox, 13, 0, 0, 1, 1, 1, 0);
        seconds.Add(new YahooLabel(applet.LookupString(TextId.Seconds)), 13, 0, 0, 1, 1, 2, 0);
        TimerTextBox.SetEnabled(true);
        _timerCards.Add(new YahooLabel("Shot timer"), 0);
        _timerCards.Add(seconds, 1);
        _timerCards.ShowCard(0);
        _gameOptions.Add(_timerCards, 17, 0, 0, 1, 1, 1, 1);

        _gameOptionsCards.Add(new YahooControl(), 0);
        _gameOptionsCards.Add(_gameOptions, 1);
        Add(_gameOptionsCards, 17, 0, 0, 2, 1, 0, 4);
        _gameOptionsCards.ShowCard(1);

        _description = new TableDescription(applet.TimerHandler, applet);
        Add(_description, 2, 1, 0, 7);

        var buttons = new YahooControl(1);
        Add(buttons, 10, 0, 0, 2, 1, 0, 8);
        buttons.Add(StartButton, 0, 0, 2);
        buttons.Add(CancelButton, 1, 0, 2);

        Show();
    }

    public YahooCheckBox RatedCheckBox { get; }

    /// <summary>8-Ball Training (the first radio button).</summary>
    public YahooCheckBox TrainingCheckBox { get; }

    public YahooCheckBox NineBallTrainingCheckBox { get; }

    public YahooCheckBox EightBallGameCheckBox { get; }

    public YahooCheckBox NineBallGameCheckBox { get; }

    public YahooCheckBox TimerCheckBox { get; }

    public YahooCheckBox ForceForfeitCheckBox { get; }

    /// <summary>The shot timer's seconds.</summary>
    public YahooNumericTextBox TimerTextBox { get; }

    /// <summary>The Start button.</summary>
    public YahooButton StartButton { get; }

    /// <summary>The Cancel button.</summary>
    public YahooButton CancelButton { get; }

    /// <summary>The table last asked for, or null.</summary>
    public TableOptions? Options { get; private set; }

    /// <summary>The description box.</summary>
    public TableDescription Description => _description;

    public override bool OnActionEvent(ActionEvent e)
    {
        if (e.Target == StartButton)
        {
            Start();
            return true;
        }

        if (e.Target != RatedCheckBox)
        {
            if (e.Target == TimerCheckBox)
            {
                if (TimerCheckBox.IsChecked)
                {
                    _timerCards.ShowCard(1);
                }
                else
                {
                    _timerCards.ShowCard(0);
                }
            }
            else if (e.Target is YahooCheckBox)
            {
                if (EightBallGameCheckBox.IsChecked || NineBallGameCheckBox.IsChecked)
                {
                    _gameOptionsCards.ShowCard(1);
                }
                else
                {
                    _gameOptionsCards.ShowCard(0);
                    RatedCheckBox.SetChecked(false);
                }
            }
            else if (e.Target == CancelButton)
            {
                Close();
                return true;
            }
        }

        return false;
    }

    /// <summary>Asks for the table, unless its shot timer can't be: then the player is told what it takes, and may put it right.</summary>
    private void Start()
    {
        var isTraining = TrainingCheckBox.IsChecked || NineBallTrainingCheckBox.IsChecked;
        var isTimed = !isTraining && TimerCheckBox.IsChecked;
        var isNumber = int.TryParse(TimerTextBox.GetText(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds);
        var options = new TableOptions
        {
            Rated = RatedCheckBox.IsChecked,
            AllowForceForfeit = ForceForfeitCheckBox.IsChecked,
            Training = isTraining,
            NineBall = NineBallGameCheckBox.IsChecked || NineBallTrainingCheckBox.IsChecked,
            TimerSeconds = isTimed ? seconds : null,
            Description = _description.Text,
        };

        if (isTimed && (!isNumber || seconds == 0 || !TableRules.IsOffered(options.ToSettings())))
        {
            _ = new OkDialog(this, _applet.UiText("bad_timer", "The shot timer takes 5 to 99 seconds."), _applet);
            return;
        }

        // Out of the room there is nobody to ask.
        if (!_applet.IsConnected)
        {
            return;
        }

        Options = options;
        _applet.MakeTable(options);
        Close();
    }
}
