using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using YPool.Client.Core.Room;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Pool;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Client.Table;

/// <summary>
/// The table window's Options: the shot recorder. Shows a recorded shot on a table of its own (the live game is never
/// touched): the balls before the shot with the cue as it was aimed, the balls after, and the shot replayed exactly
/// from its saved state (also slowly, or one engine step at a time, either way, or at any step with the scrubber).
/// Steps back and forth through the recorded shots, and exports them to a file (or opens one).
/// </summary>
public sealed class ShotRecorderFrame : YahooFrame, ITimerHandler, IYesNoHandler
{
    private const int SlowFactor = 4;

    private readonly RoomApplet _applet;
    private readonly ShotRecorder _recorder;
    private readonly YahooControl _tableSlot = new();
    private readonly YahooButton _first;
    private readonly YahooButton _previous;
    private readonly YahooButton _next;
    private readonly YahooButton _last;
    private readonly YahooLabel _position = new("", TextAlignment.Center, 220);
    private readonly YahooButton _before;
    private readonly YahooButton _after;
    private readonly YahooButton _server;
    private readonly YahooButton _play;
    private readonly YahooButton _back;
    private readonly YahooButton _step;
    private readonly ShotScrubber _scrubber = new(560);
    private readonly YahooCheckBox _slow;
    private readonly YahooLabel _tick = new("", TextAlignment.Left, 160);
    private readonly YahooListBox _details;
    private readonly YahooCheckBox _record;
    private readonly YahooLabel _memory = new("", TextAlignment.Left, 300);
    private readonly YahooButton _exportShot;
    private readonly YahooButton _exportAll;
    private readonly YahooButton _open;
    private readonly YahooButton _clear;
    private readonly TimerEntry _timer;

    private Viewer? _viewer;
    private int _index = -1;
    private bool _followLatest = true;
    private bool _playing;
    private int _slowCount;
    private int _playTick;

    /// <summary>The step the table shows, for the scrubber: 0 before the strike, the last after it.</summary>
    private int _scrubTick;
    private ShotReplay? _replay;
    private YesNoDialog? _confirmOpen;

    private ShotRecorderFrame(RoomApplet applet, ShotRecorder recorder)
        : base(applet.UiText("shot_recorder_title", "Options: Shot Recorder"), false, applet.Processor)
    {
        _applet = applet;
        _recorder = recorder;
        var container = Container!;
        container.SetBackColor(new RgbColor(0xcccc99));

        container.Add(_tableSlot, 10, 1, 1, 1, 1, 0, 0, 4, 4, 4, 4);

        var navigation = new YahooControl();
        navigation.Add(_first = new YahooButton("|<"), 0, 0, 4);
        navigation.Add(_previous = new YahooButton(Text("shot_previous", "< Previous")), 1, 0, 4);
        navigation.Add(_position, 2, 0, 4);
        navigation.Add(_next = new YahooButton(Text("shot_next", "Next >")), 3, 0, 4);
        navigation.Add(_last = new YahooButton(">|"), 4, 0, 4);
        container.Add(navigation, 1, 1, 0, 1, false, 2, 4, 2, 4);

        var view = new YahooControl();
        view.Add(_before = new YahooButton(Text("shot_before", "Before")), 0, 0, 4);
        view.Add(_after = new YahooButton(Text("shot_after", "After")), 1, 0, 4);
        view.Add(_server = new YahooButton(Text("shot_server", "Server")), 2, 0, 4);
        view.Add(_play = new YahooButton(Text("shot_replay", "Replay")), 3, 0, 4);
        view.Add(_back = new YahooButton(Text("shot_step_back", "Back")), 4, 0, 4);
        view.Add(_step = new YahooButton(Text("shot_step", "Step")), 5, 0, 4);
        view.Add(_slow = new YahooCheckBox(Text("shot_slow", "Slow")), 6, 0, 8);
        view.Add(_tick, 7, 0, 8);
        container.Add(view, 1, 1, 0, 2, false, 2, 4, 2, 4);

        container.Add(_scrubber, 1, 1, 0, 3, true, 2, 4, 2, 4);

        _details = new YahooListBox(8, 560, 1, -1, null, false, false, true, null);
        _details.SetWrapLines(true);
        _details.SetBackColor(RgbColor.White);
        container.Add(_details, 1, 1, 0, 4, true, 2, 4, 2, 4);

        var bottom = new YahooControl();
        bottom.Add(_record = new YahooCheckBox(Text("shot_record", "Record shots"), null, recorder.Enabled), 0, 0, 4);
        bottom.Add(_memory, 1, 0, 8);
        bottom.Add(_exportShot = new YahooButton(Text("shot_export_one", "Export shot...")), 2, 0, 8);
        bottom.Add(_exportAll = new YahooButton(Text("shot_export_all", "Export all...")), 3, 0, 4);
        bottom.Add(_open = new YahooButton(Text("shot_open", "Open...")), 4, 0, 4);
        bottom.Add(_clear = new YahooButton(Text("shot_clear", "Clear")), 5, 0, 4);
        container.Add(bottom, 1, 1, 0, 5, false, 2, 4, 4, 4);

        _timer = applet.TimerHandler.Add(this, PoolTableClient.EngineStepMilliseconds);
        recorder.Changed += OnRecorderChanged;
        Refresh();
        Pack();
    }

    /// <summary>The applet's recorder window (made the first time), brought to the front.</summary>
    public static ShotRecorderFrame? Open(RoomApplet applet)
    {
        if (applet.ShotRecorder is not { } recorder)
        {
            return null;
        }

        if (applet.ShotRecorderWindow is not ShotRecorderFrame frame || frame.IsDisposed)
        {
            frame = new ShotRecorderFrame(applet, recorder);
            applet.ShotRecorderWindow = frame;
        }

        frame.Show();
        frame.ToFront();

        return frame;
    }

    /// <summary>The scrubber over the replay's steps.</summary>
    public ShotScrubber Scrubber => _scrubber;

    /// <summary>The step the table shows (0 before the strike, the last after it).</summary>
    public int ShownStep => _scrubTick;

    /// <summary>The shot shown (null when none is recorded).</summary>
    public ShotCapture? Current => _index >= 0 && _index < _recorder.Captures.Count ? _recorder.Captures[_index] : null;

    /// <summary>The table drawing (for tests).</summary>
    public PoolArea? Area => _viewer?.Area;

    /// <summary>The viewer's game (for tests).</summary>
    public PoolGame? ViewerGame => _viewer?.Game;

    public bool IsPlaying => _playing;

    // The controls (for tests).
    public YahooButton BeforeButton => _before;

    public YahooButton AfterButton => _after;

    public YahooButton ServerButton => _server;

    public YahooButton ExportShotButton => _exportShot;

    public YahooButton ExportAllButton => _exportAll;

    public YahooButton OpenButton => _open;

    /// <summary>The "clear the recorded shots and import?" question while it is open.</summary>
    public YesNoDialog? OpenConfirmation => _confirmOpen;

    public YahooButton LastShotButton => _last;

    public YahooButton ClearButton => _clear;

    public YahooCheckBox RecordCheckBox => _record;

    public IReadOnlyList<string> DetailLines => _details.Items.Select(item => item.Cells[0]).ToList();

    private string Text(string key, string fallback) => _applet.UiText(key, fallback);

    private void OnRecorderChanged()
    {
        if (IsDisposed)
        {
            return;
        }

        var count = _recorder.Captures.Count;

        if (_followLatest && !_playing)
        {
            Show(count - 1);
        }
        else
        {
            _index = Math.Min(_index, count - 1);
        }

        UpdateControls();
    }

    private void Refresh() => Show(_recorder.Captures.Count - 1);

    /// <summary>Shows shot <paramref name="index"/> (of <see cref="ShotRecorder.Captures"/>) as it was before the strike.</summary>
    public void Show(int index)
    {
        StopPlaying();
        _index = index;
        _replay = null;
        _followLatest = index == _recorder.Captures.Count - 1;

        if (Current is { } capture)
        {
            ShowState(capture, capture.Before, showCue: true);
            _replay = capture.Replay(recordFrames: false);
            _scrubber.SetRange(_replay.Ticks, _replay.Events.Select(replayEvent => replayEvent.Tick));
            FillDetails(capture, _replay);
        }
        else
        {
            _scrubber.SetRange(0, []);
            _details.Clear();
            _details.Add(Text("shot_none", "No shots recorded yet. Every shot at your tables is recorded while \"Record shots\" is ticked."));
        }

        UpdateControls();
    }

    private void FillDetails(ShotCapture capture, ShotReplay replay)
    {
        _details.Clear();

        foreach (var line in ShotCaptureFile.Describe(capture, replay).Split('\n'))
        {
            _details.Add(line.TrimEnd('\r'));
        }

        foreach (var moved in capture.MovedSinceLastResult.Take(8))
        {
            _details.Add($"  ! {moved}");
        }

        foreach (var difference in capture.ServerDifferences.Take(8))
        {
            _details.Add($"  {difference}");
        }

        foreach (var replayEvent in replay.Suspicious.Take(8))
        {
            _details.Add($"  ! {replayEvent}");
        }

        if (replay.Rules is not null)
        {
            _details.Add($"{Text("shot_rules", "Rules after the shot: ")}{replay.Rules}");
        }

        foreach (var replayEvent in replay.Events.Where(candidate => !candidate.IsSuspicious).Take(60))
        {
            _details.Add($"  {replayEvent}");
        }

        _details.ScrollToStart();
        // Re-wrapping the lines once the list is laid out scrolls it to the end (as the original's chat did): undo that then.
        _detailsToTop = 2;
    }

    private int _detailsToTop;

    private void UpdateControls()
    {
        var count = _recorder.Captures.Count;
        _position.SetCaption(count == 0 ? Text("shot_position_none", "No shots")
            : string.Create(CultureInfo.InvariantCulture, $"{_index + 1} / {count}  (#{Current?.Number})"));

        var any = Current is not null;
        _first.SetEnabled(_index > 0);
        _previous.SetEnabled(_index > 0);
        _next.SetEnabled(_index < count - 1);
        _last.SetEnabled(_index < count - 1);

        _before.SetEnabled(any);
        _after.SetEnabled(any);
        _server.SetEnabled(Current?.Server is not null);
        _play.SetEnabled(any);
        _back.SetEnabled(any && _scrubTick > 0);
        _step.SetEnabled(any);
        _scrubber.SetEnabled(any && _scrubber.Maximum > 0);
        _scrubber.SetValue(_scrubTick);
        _exportShot.SetEnabled(any && !_exporting);
        _exportAll.SetEnabled(count > 0 && !_exporting);
        _clear.SetEnabled(count > 0);

        _play.SetCaption(_playing ? Text("shot_pause", "Pause") : Text("shot_replay", "Replay"));
        _memory.SetCaption(string.Create(CultureInfo.InvariantCulture,
            $"{count} {Text("shot_shots", "shots")}, {_recorder.SizeBytes / 1024.0:0} KB ({Text("shot_keeps", "keeps the last")} {_recorder.Capacity})"));
        _tick.SetCaption(any && _scrubber.Maximum > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{Text("shot_tick", "step")} {_scrubTick} / {_scrubber.Maximum}") : "");
    }

    /// <summary>The viewer for this capture's game type (a new one when the type changes).</summary>
    private Viewer ViewerFor(ShotCapture capture)
    {
        if (_viewer is not null && _viewer.Fits(capture))
        {
            return _viewer;
        }

        _viewer?.Detach(_tableSlot, Container);
        _viewer = new Viewer(_applet, capture);
        _tableSlot.Add(_viewer.Area, 1, 1, 0, 0);
        _tableSlot.Add(_viewer.Overlay, 0, 0, true);
        _viewer.Attached();
        Pack();
        // Pack only lays the window out when its size changes, and a table for another game type is usually the same
        // size: without this the new table is never laid out (no table drawn, its controls piled up at the corner).
        Container!.Layout();
        Container.Invalidate();

        return _viewer;
    }

    private void ShowState(ShotCapture capture, PoolSnapshot state, bool showCue)
    {
        var viewer = ViewerFor(capture);
        viewer.Load(capture, state);
        viewer.Overlay.Show(showCue ? capture : null, viewer.Game, viewer.Area);
        viewer.ShowStrike(showCue ? capture : null);
        _playTick = 0;
        _scrubTick = 0;
        Container!.Invalidate();
    }

    public override bool Action(ActionEvent e)
    {
        var argument = e.Argument;

        var count = _recorder.Captures.Count;

        if (e.Target == _first)
        {
            Show(0);
        }
        else if (e.Target == _previous)
        {
            Show(Math.Max(_index - 1, 0));
        }
        else if (e.Target == _next)
        {
            Show(Math.Min(_index + 1, count - 1));
        }
        else if (e.Target == _last)
        {
            Show(count - 1);
        }
        else if (e.Target == _before && Current is { } beforeCapture)
        {
            ShowBefore(beforeCapture);
        }
        else if (e.Target == _after && Current is { } afterCapture)
        {
            ShowAfter(afterCapture);
        }
        else if (e.Target == _server && Current is { } serverCapture)
        {
            ShowServer(serverCapture);
        }
        else if (e.Target == _play)
        {
            TogglePlay();
        }
        else if (e.Target == _step)
        {
            StepOnce();
        }
        else if (e.Target == _back)
        {
            StepBack();
        }
        else if (e.Target == _scrubber)
        {
            SeekTo(e.Amount);
        }
        else if (e.Target == _record)
        {
            _recorder.Enabled = _record.IsChecked;
        }
        else if (e.Target == _exportShot && Current is { } one)
        {
            Export([one], includeFrames: true, ShotCaptureFile.SuggestedName(DateTime.Now, one.Number));
        }
        else if (e.Target == _exportAll)
        {
            Export(_recorder.Captures.ToList(), includeFrames: false, ShotCaptureFile.SuggestedName(DateTime.Now));
        }
        else if (e.Target == _open)
        {
            ConfirmOpen();
        }
        else if (e.Target == _clear)
        {
            _recorder.Clear();
            Show(-1);
        }
        else
        {
            return base.Action(e);
        }

        UpdateControls();

        return true;
    }

    private void ShowBefore(ShotCapture capture)
    {
        StopPlaying();
        ShowState(capture, capture.Before, showCue: true);
    }

    private void ShowAfter(ShotCapture capture)
    {
        StopPlaying();
        var after = capture.After ?? _replay?.After;

        if (after is not null)
        {
            ShowState(capture, after, showCue: false);
            _scrubTick = _scrubber.Maximum;
        }
    }

    /// <summary>
    /// The balls where the server's result put them: the table this client ended up with once the result arrived.
    /// Switching between After and Server shows any jump the player saw when the result replaced their own ending.
    /// </summary>
    private void ShowServer(ShotCapture capture)
    {
        if (capture.Server is not { } server)
        {
            return;
        }

        StopPlaying();
        var viewer = ViewerFor(capture);
        viewer.Load(capture, capture.After ?? _replay?.After ?? capture.Before);

        foreach (var ballPosition in server.Balls)
        {
            viewer.Game.SetPosition(ballPosition.Index, ballPosition.X, ballPosition.Y, ballPosition.Slot);
        }

        viewer.ShowBalls();
        viewer.Overlay.Show(null, viewer.Game, viewer.Area);
        viewer.ShowStrike(null);
        _playTick = 0;
        _scrubTick = _scrubber.Maximum;
        Container!.Invalidate();
    }

    /// <summary>Replay (from the start, or carry on after a pause) / Pause.</summary>
    public void TogglePlay()
    {
        if (_playing)
        {
            _playing = false;
            return;
        }

        if (Current is not { } capture)
        {
            return;
        }

        if (_viewer is null || !_viewer.Struck || _viewer.Stopped)
        {
            StartReplay(capture);
        }

        _playing = true;
        _slowCount = 0;
    }

    /// <summary>Advances the replay by one engine step (starting it if needed).</summary>
    public void StepOnce()
    {
        if (Current is not { } capture)
        {
            return;
        }

        _playing = false;

        if (_viewer is null || !_viewer.Struck || _viewer.Stopped)
        {
            StartReplay(capture);
        }

        Advance();
    }

    /// <summary>Goes back one engine step (replaying the shot up to the step before).</summary>
    public void StepBack()
    {
        if (_scrubTick > 0)
        {
            SeekTo(_scrubTick - 1);
        }
    }

    /// <summary>
    /// Shows the replay at engine step <paramref name="step"/> (0: just struck), paused. Forwards it carries on from
    /// the step shown; backwards it plays the shot again from its saved state up to that step (the replay is exact,
    /// so it is the same step).
    /// </summary>
    public void SeekTo(int step)
    {
        if (Current is not { } capture)
        {
            return;
        }

        _playing = false;
        step = Math.Clamp(step, 0, _scrubber.Maximum);

        if (_viewer is null || !_viewer.Struck || step < _playTick || (_viewer.Stopped && step < _scrubber.Maximum))
        {
            StartReplay(capture);
        }

        while (_playTick < step && !_viewer!.Stopped)
        {
            _viewer.Tick();
            _playTick++;
        }

        _scrubTick = _playTick;
        UpdateControls();
        Container!.Invalidate();
    }

    private void StartReplay(ShotCapture capture)
    {
        ShowState(capture, capture.Before, showCue: false);
        _viewer!.Strike(capture.Strike);
        _playTick = 0;
        _scrubTick = 0;
    }

    private void Advance()
    {
        if (_viewer is null || !_viewer.Struck || _viewer.Stopped)
        {
            _playing = false;
            return;
        }

        _viewer.Tick();
        _playTick++;
        _scrubTick = _playTick;

        if (_viewer.Stopped)
        {
            _playing = false;
        }

        UpdateControls();
        Container!.Invalidate();
    }

    private void StopPlaying()
    {
        _playing = false;
        _playTick = 0;
    }

    public void HandleTimer(long elapsedMs)
    {
        if (_detailsToTop > 0 && --_detailsToTop == 0)
        {
            _details.ScrollToStart();
        }

        if (!_playing || !IsVisible)
        {
            return;
        }

        if (_slow.IsChecked && ++_slowCount % SlowFactor != 0)
        {
            return;
        }

        Advance();
    }

    private async void Export(List<ShotCapture> captures, bool includeFrames, string name)
    {
        if (captures.Count == 0 || ClientPlatform.SaveFile is not { } save)
        {
            _details.Add(Text("shot_no_save", "Saving files isn't available here."));
            return;
        }

        if (_exporting)
        {
            return;
        }

        _exporting = true;
        _exportShot.SetEnabled(false);
        _exportAll.SetEnabled(false);

        try
        {
            // Each shot is replayed for the file (about 10 ms a shot): in chunks, so the client keeps going.
            var data = await ShotCaptureFile.WriteAsync(captures, includeFrames, DateTime.UtcNow, yieldEvery: 10,
                done => _memory.SetCaption(string.Create(CultureInfo.InvariantCulture,
                    $"{Text("shot_exporting", "Exporting")} {done} / {captures.Count}...")));
            UpdateControls();
            var where = await save(name, data);

            if (where is not null)
            {
                _details.Add($"{Text("shot_saved", "Saved ")}{captures.Count} {Text("shot_shots", "shots")}: {where}");
            }
        }
        catch (Exception exception)
        {
            _details.Add($"{Text("shot_save_failed", "Couldn't save: ")}{exception.Message}");
        }
        finally
        {
            _exporting = false;
            UpdateControls();
        }

        Container?.Invalidate();
    }

    private bool _exporting;

    /// <summary>
    /// Open replaces the recorded shots with the file's, so when there are any it asks first: Yes clears them and
    /// imports, No cancels.
    /// </summary>
    private void ConfirmOpen()
    {
        if (_confirmOpen is not null)
        {
            return;
        }

        if (_recorder.Captures.Count == 0)
        {
            OpenFile();
            return;
        }

        var question = string.Format(CultureInfo.InvariantCulture,
            Text("shot_open_confirm", "Importing clears the {0} recorded shot(s). Clear them and import?"), _recorder.Captures.Count);
        _confirmOpen = new YesNoDialog(Text("shot_yes", "Yes"), Text("shot_no", "No"), Container!, question, this, null);
        Container!.Invalidate();
    }

    public void HandleYes(YesNoDialog dialog)
    {
        _confirmOpen = null;
        OpenFile();
    }

    public void HandleNo(YesNoDialog dialog) => _confirmOpen = null;

    /// <summary>Picks a file and replaces the recorded shots with its shots (nothing changes if none is picked or it can't be read).</summary>
    private async void OpenFile()
    {
        if (ClientPlatform.OpenFile is not { } open)
        {
            _details.Add(Text("shot_no_open", "Opening files isn't available here."));
            return;
        }

        try
        {
            var data = await open();

            if (data is null)
            {
                return;
            }

            var shots = ShotCaptureFile.Read(data);
            StopPlaying();
            _recorder.Clear();
            _recorder.AddRange(shots);
            Show(_recorder.Captures.Count - 1);
            _details.Add($"{Text("shot_opened", "Opened ")}{shots.Count} {Text("shot_shots", "shots")}.");
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            _details.Add($"{Text("shot_open_failed", "Couldn't open the file: ")}{exception.Message}");
        }

        UpdateControls();
        Container?.Invalidate();
    }

    protected override void Close()
    {
        StopPlaying();
        base.Close();
    }

    /// <summary>Closes the window for good (the applet is closing).</summary>
    public override void Dispose()
    {
        _recorder.Changed -= OnRecorderChanged;
        _timer.Stop();
        base.Dispose();
    }

    /// <summary>
    /// A table of the recorder's own: a game that captures are restored into, drawn by a <see cref="PoolArea"/> as the
    /// table window draws its game (one per game type, since the balls differ).
    /// </summary>
    private sealed class Viewer : NullPoolHandler, IPoolAreaHandler
    {
        private readonly RoomApplet _applet;
        private readonly bool _nineBall;
        private readonly bool _training;
        private readonly int _seats;
        private bool _stopped;

        public Viewer(RoomApplet applet, ShotCapture capture)
        {
            _applet = applet;
            _nineBall = PoolGame.IsNineBallGame(capture.Properties);
            _training = PoolGame.IsTraining(capture.Properties);
            _seats = capture.Seats;

            Game = new PoolGame(new PoolContext(() => 0.0));
            Game.Initialize(capture.Properties, this, capture.Seats);
            Game.Setup();
            Game.Engine.LogMessages = false;

            Area = new PoolArea(this);
            Area.SetBackColor();
            Overlay = new ShotOverlay();
        }

        private bool _ready;

        /// <summary>Once the drawing is in the window: makes the ball sprites (and puts the cue on the window).</summary>
        public void Attached()
        {
            Area.InitializeBalls();
            Area.Deactivate();
            Area.HideCue();
            _ready = true;
        }

        /// <summary>Takes the drawing (and its cue) off the window.</summary>
        public void Detach(YahooControl slot, YahooContainer? container)
        {
            slot.Remove(Area);
            slot.Remove(Overlay);
            container?.Remove(Area.CueSprite);
        }

        public PoolGame Game { get; }

        public PoolArea Area { get; }

        public ShotOverlay Overlay { get; }

        public bool Struck { get; private set; }

        public bool Stopped => _stopped;

        public bool Fits(ShotCapture capture) =>
            PoolGame.IsNineBallGame(capture.Properties) == _nineBall && PoolGame.IsTraining(capture.Properties) == _training
            && capture.Seats == _seats;

        public void Load(ShotCapture capture, PoolSnapshot state)
        {
            state.RestoreInto(Game);
            Struck = false;
            _stopped = false;
            ShowBalls();
            Area.ShowGroups(Game.Group0);

            if (Game.Rules.IsNineBall)
            {
                Area.ShowNumbers();
            }

            Area.SwapArrow(Game.Turn);
            Area.HideCue();
        }

        /// <summary>Moves the table's ball sprites to the game's ball positions.</summary>
        public void ShowBalls()
        {
            foreach (var ball in Game.Balls)
            {
                var roll = new YVector();
                roll.SetCoordinates(ball.Roll.X.ToFloat(), ball.Roll.Y.ToFloat());
                Area.SetBallPosition(ball.Index, ball.InSlot ? BallPositionKind.Pocketed : BallPositionKind.Placed, ball.X, ball.Y, roll, ball.SpinState);
            }
        }

        /// <summary>The power bar and the English ball show <paramref name="capture"/>'s strike (null: cleared).</summary>
        public void ShowStrike(ShotCapture? capture)
        {
            if (capture is null)
            {
                Area.PullCue(0);
                Area.English.ShowOffset(0, 0);

                return;
            }

            var ball = Game.GetBall(capture.Strike.Index);
            Area.PullCue((int)Math.Clamp(Math.Round(capture.Strike.Power(ball)), 0, 120));
            Area.English.ShowOffset(capture.Strike.EnglishOffset.X.ToFloat(), capture.Strike.EnglishOffset.Y.ToFloat());
        }

        public void Strike(StrikeInfo strike)
        {
            Overlay.Show(null, Game, Area);
            Struck = Game.DoStrike(strike.Turn, strike.Index, strike.CueTip.NewCopy(), strike.EnglishOffset.NewCopy(), strike.FirstContact.NewCopy(), strike.HintBall);
            // As the client does after its own strike (the capture is taken with the engine paused).
            Game.Engine.Active = true;
            _stopped = !Struck;
            Area.HideCue();
        }

        public void Tick()
        {
            if (Struck && !_stopped)
            {
                Game.Engine.HandleTimer(PoolTableClient.EngineStepMilliseconds);
            }
        }

        // ---- IPoolHandler: the game drives the drawing, as in the table window ----
        public override void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, YIVector? roll, Vel? spin)
        {
            if (!_ready)
            {
                return; // the game is being set up, before the drawing exists
            }

            var rollVector = new YVector();

            if (roll is not null)
            {
                rollVector.SetCoordinates(roll.X.ToFloat(), roll.Y.ToFloat());
            }

            Area.SetBallPosition(index, kind, x, y, rollVector, spin);
        }

        public override void HandleStopMoving() => _stopped = true;

        public override void OnStateLoaded()
        {
            // The drawing's sprites are made once (see the constructor) and follow the balls from then on.
        }

        public override string? GetSeatName(int seat) => null;

        // ---- IPoolAreaHandler: a table nobody plays at ----
        public bool CueActive() => false;

        public void ShowMessage(string s)
        {
        }

        public bool PullHintPending
        {
            get => false;
            set
            {
            }
        }

        public List<PoolBall> GetBallInPlayArea() => Game.GetBallsInPlayArea();

        public YRectangle? BounceArea => Game.Context.Geometry.OutOfBounceArea;

        public YIPoint? CenterPoint => Game.Context.Geometry.CenterPoint;

        public FixedRectangle? InArea => Game.Context.Geometry.InArea;

        public Fixed LinearFriction => Game.Context.Geometry.LinearFriction;

        public int MySitIndex => -1;

        public Obstacle[]? Obstacles => Game.Context.Geometry.Obstacles;

        public FixedRectangle? PlayArea => Game.Context.Geometry.PlayAreaBalls;

        public YRectangle? PocketArea => Game.Context.Geometry.OutOfPocketArea;

        public PoolGame GetPool() => Game;


        public Fixed RotationFriction => Game.Context.Geometry.RotationFriction;

        public Fixed SideRotationFriction => Game.Context.Geometry.SideRotationFriction;

        public int SitCount => _training ? 1 : 2;

        public Pocket[]? Slots => Game.Context.Geometry.Pockets;

        public bool HaveInitialTimePerMove() => false;

        public void ShowTurnHint()
        {
        }

        public bool IsMyTurn() => false;

        public bool IsSmallWindows() => false;

        public string LookupString(TextId id) => _applet.LookupString(id);

        public void Reset()
        {
        }

        public void SetSlot(int slot)
        {
        }

        public void Strike()
        {
        }

        public YahooComponent GetSitContainer(int seat) => new YahooControl(120, 24);

        public void UpdatePlacedBall(int index, Fixed x, Fixed y)
        {
        }
    }
}
