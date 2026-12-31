using System;
using System.Collections.Generic;
using Xunit;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>
/// How the toolkit routes input, pinned across the change to typed events: which component gets each event, in which
/// coordinates, how it travels up to the parents and the window when nobody handles it, and what the container does
/// for hover, pressing, focus, Tab, and drag and drop.
/// </summary>
[Collection("windows")]
public sealed class EventRoutingTests : IDisposable
{
    private readonly List<string> _log = [];
    private readonly RecordingFrame _frame;
    private readonly YahooContainer _container;

    // A 400x300 window: an outer control at (50, 40) holding two leaves.
    private readonly RecordingControl _outer;
    private readonly RecordingLeaf _left;
    private readonly RecordingLeaf _right;

    public EventRoutingTests()
    {
        YahooFrame.WindowSystem = new HeadlessWindowSystem();
        _frame = new RecordingFrame(_log);
        _container = _frame.Container!;
        _outer = new RecordingControl("outer", _log, 200, 150);
        _left = new RecordingLeaf("left", _log, 60, 40);
        _right = new RecordingLeaf("right", _log, 60, 40);
        _outer.Add(_left, 10, 20, true);
        _outer.Add(_right, 100, 20, true);
        _container.Add(_outer, 50, 40, true);
        _frame.SetSize(400, 300);
        _frame.Show();
        _container.Layout();
        // The window has the keyboard (as when it is the active window).
        _container.DispatchEvent(new FocusEvent(_container, gained: true));
        _log.Clear();
    }

    public void Dispose() => YahooFrame.WindowSystem = null;

    private void Dispatch(MouseEventKind kind, int x, int y) => _container.DispatchEvent(new MouseEvent(_container, 1000, kind, x, y));

    private void Dispatch(int hand, MouseEventKind kind, int x, int y) =>
        _container.DispatchEvent(new MouseEvent(_container, 1000, kind, x, y) { Hand = hand, IsTouch = true });

    private void Dispatch(KeyEventKind kind, KeyCode key, ModifierKeys modifiers = ModifierKeys.None) =>
        _container.DispatchEvent(new KeyEvent(_container, 1000, kind, key, modifiers));

    private void Dispatch(KeyEventKind kind, char character, ModifierKeys modifiers = ModifierKeys.None) => Dispatch(kind, (KeyCode)character, modifiers);

    private void Dispatch(bool gotFocus) => _container.DispatchEvent(new FocusEvent(_container, gotFocus));

    // ---- where events go ----

    [Fact]
    public void AClickGoesToTheDeepestComponentInItsOwnCoordinates()
    {
        _left.Handles = true;

        Dispatch(MouseEventKind.Down, 50 + 10 + 7, 40 + 20 + 5);

        Assert.Equal(["left MouseDown (7,5) target=left"], _log);
    }

    [Fact]
    public void AnUnhandledEventTravelsUpInEachParentsCoordinatesThenToTheWindow()
    {
        Dispatch(MouseEventKind.Down, 50 + 10 + 7, 40 + 20 + 5);

        Assert.Equal(
        [
            "left MouseDown (7,5) target=left",
            "outer MouseDown (17,25) target=left",
            "window MouseDown (67,65) target=left",
        ], _log);
    }

    [Fact]
    public void AParentThatHandlesTheEventStopsIt()
    {
        _outer.Handles = true;

        Dispatch(MouseEventKind.Down, 50 + 10 + 7, 40 + 20 + 5);

        Assert.Equal(["left MouseDown (7,5) target=left", "outer MouseDown (17,25) target=left"], _log);
    }

    [Fact]
    public void AClickOnNothingGoesToTheContainerAndTheWindow()
    {
        Dispatch(MouseEventKind.Down, 5, 6);

        Assert.Equal(["window MouseDown (5,6) target=container"], _log);
    }

    [Fact]
    public void DragsAndTheReleaseGoToThePressedComponentWherEverThePointerIs()
    {
        _left.Handles = true;
        _right.Handles = true;

        Dispatch(MouseEventKind.Down, 70, 70);
        Dispatch(MouseEventKind.Drag, 170, 70);
        Dispatch(MouseEventKind.Up, 300, 250);
        Dispatch(MouseEventKind.Down, 170, 70);

        Assert.Equal(
        [
            "left MouseDown (10,10) target=left",
            "left MouseDrag (110,10) target=left",
            "left MouseUp (240,190) target=left",
            "right MouseDown (20,10) target=right",
        ], _log);
    }

    [Fact]
    public void TwoHandsEachHoldWhatTheyPressed()
    {
        _left.Handles = true;
        _right.Handles = true;

        Dispatch(16, MouseEventKind.Down, 70, 70);
        Dispatch(17, MouseEventKind.Down, 170, 70);
        Dispatch(16, MouseEventKind.Drag, 80, 75);
        Dispatch(17, MouseEventKind.Drag, 175, 75);
        Dispatch(16, MouseEventKind.Up, 80, 75);
        Dispatch(17, MouseEventKind.Drag, 180, 80);
        Dispatch(17, MouseEventKind.Up, 180, 80);

        Assert.Equal(
        [
            "left MouseDown (10,10) target=left",
            "right MouseDown (20,10) target=right",
            "left MouseDrag (20,15) target=left",
            "right MouseDrag (25,15) target=right",
            "left MouseUp (20,15) target=left",
            "right MouseDrag (30,20) target=right",
            "right MouseUp (30,20) target=right",
        ], _log);
    }

    [Fact]
    public void APressTakenAwayGoesToThePressedComponentAndIsOver()
    {
        _left.Handles = true;

        Dispatch(16, MouseEventKind.Down, 70, 70);
        Dispatch(16, MouseEventKind.TakenAway, 300, 250);

        Assert.Equal(["left MouseDown (10,10) target=left", "left MouseTakenAway (240,190) target=left"], _log);
        Assert.Null(_container.PressedComponent);
    }

    [Fact]
    public void AButtonWhosePressIsTakenAwayDoesNothing()
    {
        var button = new YahooButton("Start");
        _outer.Add(button, 20, 90, true);
        _container.Layout();
        var x = button.GetWorldLeft(_container) + 5;
        var y = button.GetWorldTop(_container) + 5;

        Dispatch(MouseEventKind.Down, x, y);
        Dispatch(MouseEventKind.TakenAway, x, y);
        Assert.DoesNotContain(_log, line => line.Contains("Action", StringComparison.Ordinal));

        Dispatch(MouseEventKind.Down, x, y);
        Dispatch(MouseEventKind.Up, x, y);
        Assert.Contains(_log, line => line.Contains("Action", StringComparison.Ordinal));
    }

    // ---- hover ----

    [Fact]
    public void MovingOntoAComponentEntersItAndMovingOffExitsItWhereThePointerLastWas()
    {
        _left.Handles = true;
        _right.Handles = true;

        Dispatch(MouseEventKind.Move, 70, 70);
        Dispatch(MouseEventKind.Move, 72, 71);
        Dispatch(MouseEventKind.Move, 170, 70);

        Assert.Equal(
        [
            "left MouseEnter (10,10) target=left",
            "left MouseMove (10,10) target=left",
            "left MouseMove (12,11) target=left",
            "left MouseExit (10,10) target=left",
            "right MouseEnter (20,10) target=right",
            "right MouseMove (20,10) target=right",
        ], _log);
    }

    [Fact]
    public void LeavingAndEnteringTheWindowGoesToTheHoveredComponent()
    {
        _left.Handles = true;
        Dispatch(MouseEventKind.Move, 70, 70);
        _log.Clear();

        Dispatch(MouseEventKind.Exit, 0, 0);
        Dispatch(MouseEventKind.Enter, 72, 72);

        Assert.Equal(["left MouseExit (-60,-60) target=left", "left MouseEnter (12,12) target=left"], _log);
    }

    // ---- keyboard and focus ----

    [Fact]
    public void FocusMovesWithLostThenGotAndKeysGoToTheFocusedComponent()
    {
        _left.Handles = true;
        _right.Handles = true;

        _left.RequestFocus(false);
        Dispatch(KeyEventKind.Press, 'a');
        _right.RequestFocus(false);
        Dispatch(KeyEventKind.Press, 'b', ModifierKeys.Shift);
        Dispatch(KeyEventKind.Release, 'b');
        Dispatch(KeyEventKind.ActionPress, KeyCode.Left);

        Assert.Equal(
        [
            "left GotFocus target=left",
            "left KeyPress key=97 target=left",
            "left LostFocus target=left",
            "right GotFocus target=right",
            "right KeyPress key=98 shift target=right",
            "right KeyRelease key=98 target=right",
            "right KeyAction key=1006 target=right",
        ], _log);
    }

    [Fact]
    public void TabMovesFocusToTheTabTargetInsteadOfTypingATab()
    {
        _left.Handles = true;
        _right.Handles = true;
        _left.TabTarget = _right;
        _left.RequestFocus(false);
        _log.Clear();

        Dispatch(KeyEventKind.Press, KeyCode.Tab);
        Dispatch(KeyEventKind.Press, KeyCode.Tab);

        Assert.Equal(
        [
            "left LostFocus target=left",
            "right GotFocus target=right",
            "right KeyPress key=9 target=right",
        ], _log);
    }

    [Fact]
    public void ClickingElsewhereTakesTheFocusWhenAskedTo()
    {
        _left.Handles = true;
        _right.Handles = true;
        _left.RequestFocus(true);
        _log.Clear();

        Dispatch(MouseEventKind.Down, 170, 70);
        Dispatch(KeyEventKind.Press, 'x');

        // With no focused component, keys go to the container (and so the window).
        Assert.Equal(["left LostFocus target=left", "right MouseDown (20,10) target=right", "window KeyPress key=120 target=container"], _log);
    }

    [Fact]
    public void ClickingElsewhereKeepsTheFocusOtherwise()
    {
        _left.Handles = true;
        _right.Handles = true;
        _left.RequestFocus(false);
        _log.Clear();

        Dispatch(MouseEventKind.Down, 170, 70);
        Dispatch(KeyEventKind.Press, 'x');

        Assert.Equal(["right MouseDown (20,10) target=right", "left KeyPress key=120 target=left"], _log);
    }

    [Fact]
    public void TheWindowLosingAndRegainingTheKeyboardGoesToTheFocusedComponent()
    {
        _left.Handles = true;
        _left.RequestFocus(false);
        _log.Clear();

        Dispatch(gotFocus: false);
        Dispatch(gotFocus: false);
        Dispatch(gotFocus: true);

        // The container hands its own focus events to the focused component, in that component's coordinates.
        Assert.Equal(["left LostFocus target=left", "window LostFocus target=container", "left GotFocus target=left"], _log);
    }

    // ---- drag and drop ----

    [Fact]
    public void ADraggedImageFollowsThePointerAndIsDroppedOnItsSource()
    {
        var image = new RecordingLeaf("image", _log, 10, 10);
        _left.Handles = true;
        Dispatch(MouseEventKind.Down, 70, 70);
        _left.StartDrag(image, new MouseEvent(_left, 0, MouseEventKind.Down, 10, 10), 4, 3);
        _log.Clear();

        Dispatch(MouseEventKind.Drag, 100, 90);
        Assert.Equal((94, 83), (image.Left, image.Top));
        // The drop is the container's own handling of the release, so the release must reach it.
        _left.Handles = false;
        Dispatch(MouseEventKind.Up, 120, 95);

        Assert.DoesNotContain(image, _container.Children);
        Assert.Equal(
        [
            "left MouseDrag (34,23) target=left arg=image",
            "left MouseUp (60,35) target=left",
            "outer MouseUp (70,55) target=left",
            "left DragDrop (54,28) target=image",
            "outer DragDrop (64,48) target=image",
            "window DragDrop (114,88) target=image",
        ], _log);
    }

    // ---- actions and the window ----

    [Fact]
    public void AnActionTravelsUpToTheWindowWithItsArgument()
    {
        _left.DoEvent(new ActionEvent(_left, "pressed"));

        Assert.Equal(
        [
            "left ActionEvent target=left arg=pressed",
            "outer ActionEvent target=left arg=pressed",
            "window ActionEvent target=left arg=pressed",
        ], _log);
    }

    [Fact]
    public void TheWindowsCloseButtonAndItsDefaultActionCloseIt()
    {
        _frame.OnCloseRequested();
        Assert.False(_frame.IsVisible);

        var other = new RecordingFrame(_log);
        var button = new RecordingLeaf("default", _log, 10, 10);
        other.Container!.Add(button, 0, 0, true);
        other.SetDefaultAction(button);
        other.Show();
        button.DoEvent(new ActionEvent(button));
        Assert.False(other.IsVisible);
    }

    // ---- recording components ----

    private static string Describe(string name, UiEvent uiEvent)
    {
        var (kind, detail) = uiEvent switch
        {
            MouseEvent mouse => ($"Mouse{mouse.Kind}", $" ({mouse.X},{mouse.Y})"),
            KeyEvent { Kind: KeyEventKind.Press } key => ("KeyPress", KeyDetail(key)),
            KeyEvent { Kind: KeyEventKind.Release } key => ("KeyRelease", KeyDetail(key)),
            KeyEvent { Kind: KeyEventKind.ActionPress } key => ("KeyAction", KeyDetail(key)),
            KeyEvent key => ("KeyActionRelease", KeyDetail(key)),
            ActionEvent => ("ActionEvent", ""),
            FocusEvent focus => (focus.Gained ? "GotFocus" : "LostFocus", ""),
            DragDropEvent drop => ("DragDrop", $" ({drop.X},{drop.Y})"),
            WindowCloseEvent => ("WindowClose", ""),
            _ => (uiEvent.GetType().Name, ""),
        };
        var target = uiEvent.Target switch
        {
            INamed named => named.Name,
            YahooContainer => "container",
            null => "null",
            var other => other.GetType().Name,
        };
        var argument = uiEvent switch
        {
            ActionEvent { Argument: INamed named } => $" arg={named.Name}",
            ActionEvent { Argument: { } value } => $" arg={value}",
            MouseEvent { DraggedImage: INamed named } => $" arg={named.Name}",
            _ => "",
        };

        return $"{name} {kind}{detail} target={target}{argument}";

        static string KeyDetail(KeyEvent key) => $" key={(int)key.Key}{(key.ShiftDown ? " shift" : "")}";
    }

    private interface INamed
    {
        string Name { get; }
    }

    /// <summary>A leaf component: logs every event it is given; handles them when <see cref="Handles"/>.</summary>
    private sealed class RecordingLeaf(string name, List<string> log, int width, int height) : YahooComponent(width, height), INamed
    {
        public string Name => name;

        public bool Handles { get; set; }

        public override bool ProcessEvent(UiEvent uiEvent)
        {
            log.Add(Describe(name, uiEvent));
            return Handles;
        }
    }

    /// <summary>A control holding others: logs what reaches it; handles it when <see cref="Handles"/>.</summary>
    private sealed class RecordingControl : YahooControl, INamed
    {
        private readonly List<string> _log;

        public RecordingControl(string name, List<string> log, int width, int height)
            : base(width, height)
        {
            Name = name;
            _log = log;
        }

        public string Name { get; }

        public bool Handles { get; set; }

        public override bool ProcessEvent(UiEvent uiEvent)
        {
            _log.Add(Describe(Name, uiEvent));
            return Handles;
        }
    }

    /// <summary>The window: logs what nothing in it handled (and still lets the frame act on it).</summary>
    private sealed class RecordingFrame(List<string> log) : YahooFrame("routing", true, new Processor())
    {
        public override bool HandleEvent(UiEvent uiEvent)
        {
            if (uiEvent is not (WindowCloseEvent or FocusEvent { Gained: true } or ActionEvent { Argument: null }))
            {
                log.Add(Describe("window", uiEvent));
            }

            return base.HandleEvent(uiEvent);
        }
    }
}
