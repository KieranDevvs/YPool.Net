using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Avalonia;
using YPool.Client.Drawing;
using YPool.Client.Hosting;
using YPool.Client.Phone;
using YPool.Client.Room;

namespace YPool.Client.Browser;

/// <summary>The phone's screens in a browser: elements of the page's own (<c>phone.js</c>), over the canvas that the table is drawn on.</summary>
internal sealed class PhonePage : IPhonePage
{
    private readonly PageWindowSystem _windows;
    private readonly PhoneScreen _screen;

    public PhonePage(RoomApplet applet, PageWindowSystem windows)
    {
        _windows = windows;
        _screen = new PhoneScreen(applet, this, () => windows.Windows.Select(window => window.Frame));
    }

    public void Tick(long nowMilliseconds) => _screen.Tick(nowMilliseconds);

    /// <summary>Tells the page now, as the client goes away.</summary>
    public void Update() => _screen.Show();

    public void Start(IReadOnlyDictionary<string, string> words, IReadOnlyDictionary<string, string> pictures)
    {
        // The page writes in the client's own letters.
        BrowserInterop.LoadFont("normal", Fonts.FileOf("", FontStyle.Plain));
        BrowserInterop.LoadFont("bold", Fonts.FileOf("", FontStyle.Bold));
        BrowserInterop.StartPhone(JsonSerializer.Serialize(words, PhoneJson.Default.IReadOnlyDictionaryStringString),
            JsonSerializer.Serialize(pictures, PhoneJson.Default.IReadOnlyDictionaryStringString), Do);
    }

    public void Show(string state) => BrowserInterop.ShowPhone(state);

    public void ShowCue(int pull, int markX, int markY) => BrowserInterop.ShowCue(pull, markX, markY);

    private void Do(string action, string target, string value)
    {
        if (action == "stage")
        {
            var sides = value.Split(' ').Select(side => double.Parse(side, CultureInfo.InvariantCulture)).ToArray();
            _windows.Stage = new Rect(sides[0], sides[1], sides[2], sides[3]);

            return;
        }

        _screen.Do(action, target, value);
    }
}
