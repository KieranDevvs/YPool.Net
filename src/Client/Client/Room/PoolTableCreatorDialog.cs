using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// The "Game Options" dialog of a new pool table: the game (8-Ball, 9-Ball,
/// or practice), Rated game, Shot timer (with its seconds), Allow Force Forfeit, a description, Start / Cancel.
/// The rated / timer / forfeit options are only shown for a game; the seconds box only with the timer ticked.
/// </summary>
internal sealed class PoolTableCreatorDialog : YahooDialog
{
    private readonly TableCreator _creator;

    /// <summary>Two cards: nothing (practice) / the game options.</summary>
    private readonly YahooControl _gameOptionsCards;

    /// <summary>The game options (rated, timer, force forfeit).</summary>
    private readonly YahooControl _gameOptions;

    /// <summary>Two cards: the "Shot timer" caption / the seconds box.</summary>
    private readonly YahooControl _timerCards;

    /// <summary>What the dialog is shown over (kept, unused).</summary>
    private readonly YahooControl _owner;

    private readonly TableDescription _description;

    public PoolTableCreatorDialog(TableCreator creator, YahooControl owner)
        : base(owner, creator.GetApplet().LookupString(TextId.CreateTableTitle))
    {
        TimerTextBox = new YahooNumericTextBox(creator.Applet!.TimerHandler, "30", 20);
        _owner = owner;
        StartButton = new YahooButton(creator.GetApplet().LookupString(TextId.CreateTableStart));
        CancelButton = new YahooButton(creator.GetApplet().LookupString(TextId.CreateTableCancel));
        _creator = creator;

        var category = creator.GetApplet().GetParameter("category");
        var competitive = category is not null && category != "social";

        TrainingCheckBox = new YahooCheckBox("8-Ball Training", null, competitive);
        Add(TrainingCheckBox, 17, 0, 0, 2, 1, 0, 0);
        TrainingCheckBox.SetChecked(false);
        NineBallTrainingCheckBox = new YahooCheckBox("9-Ball Training", TrainingCheckBox, competitive);

        if (creator.GetApplet().LookupString(TextId.NineBallAvailable) == "y")
        {
            Add(NineBallTrainingCheckBox, 17, 0, 0, 2, 1, 0, 1);
        }

        NineBallTrainingCheckBox.SetChecked(false);
        EightBallGameCheckBox = new YahooCheckBox("8-Ball", TrainingCheckBox, competitive);
        Add(EightBallGameCheckBox, 17, 0, 0, 2, 1, 0, 2);
        EightBallGameCheckBox.SetChecked(true);
        NineBallGameCheckBox = new YahooCheckBox("9-Ball", TrainingCheckBox, competitive);

        if (creator.GetApplet().LookupString(TextId.NineBallAvailable) == "y")
        {
            Add(NineBallGameCheckBox, 17, 0, 0, 2, 1, 0, 3);
        }

        NineBallGameCheckBox.SetChecked(false);

        AutomaticCheckBox = new YahooCheckBox("Automatic", null, competitive);
        AutomaticCheckBox.SetChecked(false);

        _gameOptionsCards = new YahooControl(2);
        _gameOptions = new YahooControl(0);
        RatedCheckBox = new YahooCheckBox(creator.GetApplet().LookupString(TextId.RatedGame), null, competitive);
        _gameOptions.Add(RatedCheckBox, 17, 0, 0, 2, 1, 0, 0);
        RatedCheckBox.SetChecked(true);
        TimerCheckBox = new YahooCheckBox("");
        _gameOptions.Add(TimerCheckBox, 17, 0, 0, 1, 1, 0, 1);
        ForceForfeitCheckBox = new YahooCheckBox("Allow Force Forfeit");
        ForceForfeitCheckBox.SetChecked(true);
        _gameOptions.Add(ForceForfeitCheckBox, 17, 0, 0, 2, 1, 0, 2);

        _timerCards = new YahooControl(2);
        var seconds = new YahooControl(0);
        seconds.Add(new YahooLabel(creator.GetApplet().LookupString(TextId.TimePerMove)), 17, 0, 0, 1, 1, 0, 0);
        seconds.Add(TimerTextBox, 13, 0, 0, 1, 1, 1, 0);
        seconds.Add(new YahooLabel(creator.GetApplet().LookupString(TextId.Seconds)), 13, 0, 0, 1, 1, 2, 0);
        TimerTextBox.SetEnabled(true);
        _timerCards.Add(new YahooLabel("Shot timer"), 0);
        _timerCards.Add(seconds, 1);
        _timerCards.ShowCard(0);
        _gameOptions.Add(_timerCards, 17, 0, 0, 1, 1, 1, 1);

        _gameOptionsCards.Add(new YahooControl(), 0);
        _gameOptionsCards.Add(_gameOptions, 1);
        Add(_gameOptionsCards, 17, 0, 0, 2, 1, 0, 4);
        _gameOptionsCards.ShowCard(1);

        _description = new TableDescription(creator.GetApplet().TimerHandler, creator.GetApplet());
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

    /// <summary>The automatic-table option (never shown).</summary>
    public YahooCheckBox AutomaticCheckBox { get; }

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

    /// <summary>The description box.</summary>
    public TableDescription Description => _description;

    public override bool OnActionEvent(ActionEvent e)
    {
        if (e.Target == StartButton)
        {
            if (RatedCheckBox.IsChecked)
            {
                _creator.AddProperty("rd", "");
            }

            if (!ForceForfeitCheckBox.IsChecked)
            {
                _creator.AddProperty("ff", "");
            }

            if (TrainingCheckBox.IsChecked || NineBallTrainingCheckBox.IsChecked)
            {
                _creator.AddProperty("training", "");
            }

            if (AutomaticCheckBox.IsChecked)
            {
                _creator.AddProperty("automat", "");
            }

            if (EightBallGameCheckBox.IsChecked)
            {
                _creator.AddProperty("eightBallGame", "");

                if (TimerCheckBox.IsChecked)
                {
                    _creator.AddProperty("timer", TimerTextBox.GetText());
                }
            }

            if (NineBallGameCheckBox.IsChecked || NineBallTrainingCheckBox.IsChecked)
            {
                _creator.AddProperty("nineBallGame", "");

                if (NineBallGameCheckBox.IsChecked && TimerCheckBox.IsChecked)
                {
                    _creator.AddProperty("timer", TimerTextBox.GetText());
                }
            }

            _description.AddTo(_creator);
            _creator.MakeTable();
            Close();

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
                _creator.Cancel();
                return true;
            }
        }

        return false;
    }
}
