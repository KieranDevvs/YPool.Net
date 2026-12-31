using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using YPool.Client.Phone;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;

namespace YPool.Client.Tests;

/// <summary>A phone's page without a phone: it keeps what it is told, and the tests press what is on it.</summary>
internal sealed class FakePhonePage : IPhonePage
{
    private readonly RoomApplet _applet;

    public FakePhonePage(SimulatedRoom room, RoomApplet applet)
    {
        _applet = applet;
        Screen = new PhoneScreen(applet, this, () => room.Windows.VisibleFrames.Reverse().Where(IsOurs));
    }

    public PhoneScreen Screen { get; }

    public IReadOnlyDictionary<string, string> Words { get; private set; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> Pictures { get; private set; } = new Dictionary<string, string>();

    public string Json { get; private set; } = "";

    public PhoneState State { get; private set; } = null!;

    /// <summary>How many times it was told.</summary>
    public int Tellings { get; private set; }

    public (int Pull, int X, int Y) Cue { get; private set; }

    public PhoneTable Table => State.Table!;

    public void Start(IReadOnlyDictionary<string, string> words, IReadOnlyDictionary<string, string> pictures) => (Words, Pictures) = (words, pictures);

    public void Show(string state)
    {
        Json = state;
        State = JsonSerializer.Deserialize(state, PhoneJson.Default.PhoneState)!;
        Tellings++;
    }

    public void ShowCue(int pull, int markX, int markY) => Cue = (pull, markX, markY);

    public void Use(PhoneItem item, string value = "") => Screen.Do("use", $"{item.Id}", value);

    /// <summary>The item called <paramref name="text"/> in the window on top.</summary>
    public PhoneItem Find(string text) => State.Sheets[^1].Items.First(item => item.Text == text);

    private bool IsOurs(YahooFrame frame) => frame switch
    {
        RoomFrame => frame == _applet.Frame,
        YahooTableFrame => SimulatedRoom.WindowsOf(_applet).Any(table => ((TableTitle)table.Shell!).Frame == frame),
        _ => true,
    };
}
