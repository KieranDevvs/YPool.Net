using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Xunit;
using YPool.Client.Hosting;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>What the toolkit is told of the mouse, the fingers and the keys (real Avalonia input, headless).</summary>
[Collection("windows")]
public sealed class CanvasInputTests : IDisposable
{
    private readonly Recorder _recorder = new();
    private readonly Headless _headless = new();
    private readonly Window _page;
    private readonly TextBox _other = new() { Width = 100, Height = 30 };

    public CanvasInputTests()
    {
        _headless.Container.Add(_recorder, 1, 1, 0, 0);
        _headless.Show();
        var panel = new StackPanel();
        panel.Children.Add(new CanvasControl(_headless.Surface));
        panel.Children.Add(_other);
        _page = new Window { Width = 400, Height = 300, Content = panel };
        _page.Show();
        Settle();
        var at = ((Visual)panel.Children[0]).TranslatePoint(default, _page)!.Value;
        Assert.Equal(0, at.Y);
        Left = at.X;
        _recorder.Log.Clear();
    }

    private double Left { get; }

    private List<string> Log => _recorder.Log;

    public void Dispose()
    {
        _page.Close();
        _headless.Dispose();
    }

    private static void Settle() => Dispatcher.UIThread.RunJobs();

    private Point At(int x, int y) => new(Left + x, y);

    [AvaloniaFact]
    public void EachButtonOfTheMouseIsAHandOfItsOwn()
    {
        _page.MouseMove(At(50, 50));
        Log.Clear();
        _page.MouseDown(At(50, 50), MouseButton.Left);
        _page.MouseDown(At(50, 50), MouseButton.Right, RawInputModifiers.LeftMouseButton);
        _page.MouseMove(At(60, 55), RawInputModifiers.LeftMouseButton | RawInputModifiers.RightMouseButton);
        _page.MouseUp(At(60, 55), MouseButton.Left, RawInputModifiers.RightMouseButton);
        _page.MouseMove(At(70, 60), RawInputModifiers.RightMouseButton);
        _page.MouseUp(At(70, 60), MouseButton.Right);
        Settle();

        Assert.Equal(
        [
            "Down 0 (50,50)",
            "Down 2 (50,50) Meta",
            "Drag 0 (60,55)",
            "Drag 2 (60,55) Meta",
            "Up 0 (60,55)",
            "Drag 2 (70,60) Meta",
            "Up 2 (70,60) Meta",
        ], Log);
    }

    [AvaloniaFact]
    public void EachFingerIsAHandOfItsOwn()
    {
        var first = _page.TouchBegin(At(20, 20));
        var second = _page.TouchBegin(At(120, 90));
        _page.TouchMove(second, At(130, 95));
        _page.TouchEnd(first, At(20, 20));
        _page.TouchEnd(second, At(130, 95));
        Settle();

        var hands = Log.FindAll(line => line.StartsWith("Down", StringComparison.Ordinal)).ConvertAll(line => line.Split(' ')[1]);
        Assert.Equal(2, new HashSet<string>(hands).Count);
        Assert.DoesNotContain("0", hands);
        Assert.Equal(
        [
            $"Down {hands[0]} (20,20)",
            $"Down {hands[1]} (120,90)",
            $"Drag {hands[1]} (130,95)",
            $"Up {hands[0]} (20,20)",
            $"Up {hands[1]} (130,95)",
        ], Log.FindAll(line => !line.StartsWith("Enter", StringComparison.Ordinal) && !line.StartsWith("Exit", StringComparison.Ordinal)
            && !line.StartsWith("Move", StringComparison.Ordinal)));
    }

    /// <summary>The system takes the mouse from the window, or another control does: what was pressed is let go of without a release.</summary>
    [AvaloniaFact]
    public void AMouseTakenAwayLetsGoWithoutARelease()
    {
        IPointer? pointer = null;
        _page.AddHandler(InputElement.PointerPressedEvent, (_, pressed) => pointer = pressed.Pointer, handledEventsToo: true);
        _page.MouseDown(At(50, 50), MouseButton.Left);
        Log.Clear();

        pointer!.Capture(_other);
        Assert.Equal("TakenAway 0 (50,50)", Log[0]);

        _page.MouseUp(At(50, 50), MouseButton.Left);
        Settle();
        Assert.DoesNotContain(Log, line => line.StartsWith("Up", StringComparison.Ordinal));
    }

    /// <summary>The space bar comes as text when it goes down, over and over while it is held; that it comes up is told as well.</summary>
    [AvaloniaFact]
    public void TheSpaceBarIsHeardComingUp()
    {
        Click();
        _page.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        _page.KeyTextInput(" ");
        _page.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        _page.KeyTextInput(" ");
        _page.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");

        Assert.Equal(["Press Space", "Press Space", "Release Space"], Log);
    }

    [AvaloniaFact]
    public void TheArrowKeysAreHeardGoingDownAndComingUp()
    {
        Click();
        _page.KeyPress(Key.Left, RawInputModifiers.Shift, PhysicalKey.ArrowLeft, null);
        _page.KeyRelease(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);

        Assert.Equal(["ActionPress Left Shift", "ActionRelease Left"], Log);
    }

    [AvaloniaFact]
    public void LosingTheKeyboardIsTold()
    {
        Click();
        _other.Focus();
        Settle();

        Assert.Equal(["Focus lost"], Log);
    }

    /// <summary>A click gives the canvas the keyboard, and the recorder in it.</summary>
    private void Click()
    {
        _page.MouseDown(At(50, 50), MouseButton.Left);
        _page.MouseUp(At(50, 50), MouseButton.Left);
        _recorder.RequestFocus(false);
        Settle();
        Log.Clear();
    }

    /// <summary>Writes down what it is told.</summary>
    private sealed class Recorder() : YahooComponent(200, 150)
    {
        public List<string> Log { get; } = [];

        public override bool ProcessEvent(UiEvent uiEvent)
        {
            Log.Add(uiEvent switch
            {
                MouseEvent mouse => $"{mouse.Kind} {mouse.Hand} ({mouse.X},{mouse.Y}){Held(mouse.Modifiers)}",
                KeyEvent key => $"{key.Kind} {key.Key}{Held(key.Modifiers)}",
                FocusEvent focus => focus.Gained ? "Focus gained" : "Focus lost",
                _ => uiEvent.ToString() ?? "",
            });

            return true;
        }

        private static string Held(ModifierKeys modifiers) => modifiers == ModifierKeys.None ? "" : $" {modifiers}";
    }
}
