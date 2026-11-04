using System;
using System.Collections.Generic;
using Xunit;
using YPool.Client.Awt;
using YPool.Client.Toolkit;

namespace YPool.Client.Tests;

/// <summary>
/// How the toolkit routes input, pinned before its event model is replaced: which component gets each event, in which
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
        Dispatch(JEvent.GotFocus, 0, 0);
        _log.Clear();
    }

    public void Dispose() => YahooFrame.WindowSystem = null;

    private void Dispatch(int id, int x, int y, int key = 0, int modifiers = 0) =>
        _container.DispatchEvent(new JEvent(_container, 1000, id, x, y, key, modifiers));

    // ---- where events go ----

    [Fact]
    public void AClickGoesToTheDeepestComponentInItsOwnCoordinates()
    {
        _left.Handles = true;

        Dispatch(JEvent.MouseDown, 50 + 10 + 7, 40 + 20 + 5);

        Assert.Equal(["left MouseDown (7,5) target=left"], _log);
    }

    [Fact]
    public void AnUnhandledEventTravelsUpInEachParentsCoordinatesThenToTheWindow()
    {
        Dispatch(JEvent.MouseDown, 50 + 10 + 7, 40 + 20 + 5);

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

        Dispatch(JEvent.MouseDown, 50 + 10 + 7, 40 + 20 + 5);

        Assert.Equal(["left MouseDown (7,5) target=left", "outer MouseDown (17,25) target=left"], _log);
    }

    [Fact]
    public void AClickOnNothingGoesToTheContainerAndTheWindow()
    {
        Dispatch(JEvent.MouseDown, 5, 6);

        Assert.Equal(["window MouseDown (5,6) target=container"], _log);
    }

    [Fact]
    public void DragsAndTheReleaseGoToThePressedComponentWherEverThePointerIs()
    {
        _left.Handles = true;
        _right.Handles = true;

        Dispatch(JEvent.MouseDown, 70, 70);
        Dispatch(JEvent.MouseDrag, 170, 70);
        Dispatch(JEvent.MouseUp, 300, 250);
        Dispatch(JEvent.MouseDown, 170, 70);

        Assert.Equal(
        [
            "left MouseDown (10,10) target=left",
            "left MouseDrag (110,10) target=left",
            "left MouseUp (240,190) target=left",
            "right MouseDown (20,10) target=right",
        ], _log);
    }

    // ---- hover ----

    [Fact]
    public void MovingOntoAComponentEntersItAndMovingOffExitsItWhereThePointerLastWas()
    {
        _left.Handles = true;
        _right.Handles = true;

        Dispatch(JEvent.MouseMove, 70, 70);
        Dispatch(JEvent.MouseMove, 72, 71);
        Dispatch(JEvent.MouseMove, 170, 70);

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
        Dispatch(JEvent.MouseMove, 70, 70);
        _log.Clear();

        Dispatch(JEvent.MouseExit, 0, 0);
        Dispatch(JEvent.MouseEnter, 72, 72);

        Assert.Equal(["left MouseExit (-60,-60) target=left", "left MouseEnter (12,12) target=left"], _log);
    }

    // ---- keyboard and focus ----

    [Fact]
    public void FocusMovesWithLostThenGotAndKeysGoToTheFocusedComponent()
    {
        _left.Handles = true;
        _right.Handles = true;

        _left.RequestFocus(false);
        Dispatch(JEvent.KeyPress, 0, 0, 'a');
        _right.RequestFocus(false);
        Dispatch(JEvent.KeyPress, 0, 0, 'b', JEvent.ShiftMask);
        Dispatch(JEvent.KeyRelease, 0, 0, 'b');
        Dispatch(JEvent.KeyAction, 0, 0, JEvent.Left);

        Assert.Equal(
        [
            "left GotFocus (0,0) target=left",
            "left KeyPress key=97 target=left",
            "left LostFocus (0,0) target=left",
            "right GotFocus (0,0) target=right",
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

        Dispatch(JEvent.KeyPress, 0, 0, JEvent.Tab);
        Dispatch(JEvent.KeyPress, 0, 0, JEvent.Tab);

        Assert.Equal(
        [
            "left LostFocus (0,0) target=left",
            "right GotFocus (0,0) target=right",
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

        Dispatch(JEvent.MouseDown, 170, 70);
        Dispatch(JEvent.KeyPress, 0, 0, 'x');

        // With no focused component, keys go to the container (and so the window).
        Assert.Equal(["left LostFocus (0,0) target=left", "right MouseDown (20,10) target=right", "window KeyPress key=120 target=container"], _log);
    }

    [Fact]
    public void ClickingElsewhereKeepsTheFocusOtherwise()
    {
        _left.Handles = true;
        _right.Handles = true;
        _left.RequestFocus(false);
        _log.Clear();

        Dispatch(JEvent.MouseDown, 170, 70);
        Dispatch(JEvent.KeyPress, 0, 0, 'x');

        Assert.Equal(["right MouseDown (20,10) target=right", "left KeyPress key=120 target=left"], _log);
    }

    [Fact]
    public void TheWindowLosingAndRegainingTheKeyboardGoesToTheFocusedComponent()
    {
        _left.Handles = true;
        _left.RequestFocus(false);
        _log.Clear();

        Dispatch(JEvent.LostFocus, 0, 0);
        Dispatch(JEvent.LostFocus, 0, 0);
        Dispatch(JEvent.GotFocus, 0, 0);

        // The container hands its own focus events to the focused component, in that component's coordinates.
        Assert.Equal(["left LostFocus (-60,-60) target=left", "window LostFocus (0,0) target=container", "left GotFocus (-60,-60) target=left"], _log);
    }

    // ---- drag and drop ----

    [Fact]
    public void ADraggedImageFollowsThePointerAndIsDroppedOnItsSource()
    {
        var image = new RecordingLeaf("image", _log, 10, 10);
        _left.Handles = true;
        Dispatch(JEvent.MouseDown, 70, 70);
        _left.StartDrag(image, new JEvent(_left, 0, JEvent.MouseDown, 10, 10, 0, 0), 4, 3);
        _log.Clear();

        Dispatch(JEvent.MouseDrag, 100, 90);
        Assert.Equal((94, 83), (image.Left, image.Top));
        // The drop is the container's own handling of the release, so the release must reach it.
        _left.Handles = false;
        Dispatch(JEvent.MouseUp, 120, 95);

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
        _left.DoEvent(new JEvent(_left, JEvent.ActionEvent, "pressed"));

        Assert.Equal(
        [
            "left ActionEvent (0,0) target=left arg=pressed",
            "outer ActionEvent (10,20) target=left arg=pressed",
            "window ActionEvent (60,60) target=left arg=pressed",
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
        button.DoEvent(new JEvent(button, JEvent.ActionEvent, null));
        Assert.False(other.IsVisible);
    }

    // ---- recording components ----

    private static string Describe(string name, JEvent uiEvent)
    {
        var kind = uiEvent.Id switch
        {
            JEvent.MouseDown => "MouseDown",
            JEvent.MouseUp => "MouseUp",
            JEvent.MouseDrag => "MouseDrag",
            JEvent.MouseMove => "MouseMove",
            JEvent.MouseEnter => "MouseEnter",
            JEvent.MouseExit => "MouseExit",
            JEvent.KeyPress => "KeyPress",
            JEvent.KeyRelease => "KeyRelease",
            JEvent.KeyAction => "KeyAction",
            JEvent.KeyActionRelease => "KeyActionRelease",
            JEvent.ActionEvent => "ActionEvent",
            JEvent.GotFocus => "GotFocus",
            JEvent.LostFocus => "LostFocus",
            JEvent.DragDrop => "DragDrop",
            JEvent.WindowDestroy => "WindowDestroy",
            _ => $"id{uiEvent.Id}",
        };
        var where = uiEvent.Id is >= JEvent.KeyPress and <= JEvent.KeyActionRelease ? $"key={uiEvent.Key}{(uiEvent.ShiftDown ? " shift" : "")}" : $"({uiEvent.X},{uiEvent.Y})";
        var target = uiEvent.Target switch
        {
            INamed named => named.Name,
            YahooContainer => "container",
            null => "null",
            var other => other.GetType().Name,
        };
        var argument = uiEvent.Argument switch
        {
            null => "",
            INamed named => $" arg={named.Name}",
            var other => $" arg={other}",
        };

        return $"{name} {kind} {where} target={target}{argument}";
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

        public override bool ProcessEvent(JEvent uiEvent)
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

        public override bool ProcessEvent(JEvent uiEvent)
        {
            _log.Add(Describe(Name, uiEvent));
            return Handles;
        }
    }

    /// <summary>The window: logs what nothing in it handled (and still lets the frame act on it).</summary>
    private sealed class RecordingFrame(List<string> log) : YahooFrame("routing", true, new Processor())
    {
        public override bool HandleEvent(JEvent uiEvent)
        {
            if (uiEvent.Id is not (JEvent.WindowDestroy or JEvent.GotFocus) && uiEvent.Id != JEvent.ActionEvent || uiEvent.Argument is not null)
            {
                log.Add(Describe("window", uiEvent));
            }

            return base.HandleEvent(uiEvent);
        }
    }
}
